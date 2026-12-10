using System.Diagnostics;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StyledTextToPdf.Models;
using StyledTextToPdf.Services;

namespace StyledTextToPdf.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private StyledDocument _document = new();

    [ObservableProperty]
    private string _outputFolder = AppSettings.LoadParentFolder() ?? GetDefaultOutputFolder();

    [ObservableProperty]
    private string _folderName = string.Empty;

    [ObservableProperty]
    private string _fileName = AppSettings.LoadFileName() ?? "Francisco.pdf";

    [ObservableProperty]
    private string _statusMessage = "Paste or type resume text, then Preview or Generate PDF.";

    [ObservableProperty]
    private string _editorText = string.Empty;

    [ObservableProperty]
    private string _jobDescriptionText = string.Empty;

    [ObservableProperty]
    private bool _hasContent;

    [ObservableProperty]
    private bool _hasJobDescription;

    [ObservableProperty]
    private string _lastSavedPath = string.Empty;

    [ObservableProperty]
    private string _lastSavedFolder = string.Empty;

    [ObservableProperty]
    private bool _hasLastSavedPath;

    [ObservableProperty]
    private bool _folderAlreadyExists;

    public MainViewModel()
    {
        RefreshFolderExists();
    }

    public Func<Task<IReadOnlyList<IStorageFolder>>>? PickFolderAsync { get; set; }
    public Func<Task<(string? Html, string? Plain)>>? ReadClipboardAsync { get; set; }

    partial void OnEditorTextChanged(string value)
    {
        HasContent = !string.IsNullOrWhiteSpace(value);
        _document = StyledDocument.FromPlainText(value ?? string.Empty);
    }

    partial void OnJobDescriptionTextChanged(string value)
    {
        HasJobDescription = !string.IsNullOrWhiteSpace(value);
    }

    partial void OnLastSavedPathChanged(string value)
    {
        HasLastSavedPath = !string.IsNullOrWhiteSpace(value) && File.Exists(value);
        LastSavedFolder = HasLastSavedPath
            ? Path.GetDirectoryName(value) ?? string.Empty
            : string.Empty;
    }

    partial void OnFileNameChanged(string value) => AppSettings.SaveFileName(value);

    partial void OnFolderNameChanged(string value) => RefreshFolderExists();

    partial void OnOutputFolderChanged(string value)
    {
        AppSettings.SaveParentFolder(value);
        RefreshFolderExists();
    }

    private void RefreshFolderExists()
    {
        var exists = FolderNameExists();
        FolderAlreadyExists = exists;
        if (exists)
        {
            StatusMessage = $"A folder named \"{FolderName.Trim()}\" already exists.";
            return;
        }

        if (StatusMessage.StartsWith("A folder named ", StringComparison.Ordinal))
        {
            StatusMessage = "Paste or type resume text, then Preview or Generate PDF.";
        }
    }

    private bool FolderNameExists()
    {
        if (string.IsNullOrWhiteSpace(FolderName) || string.IsNullOrWhiteSpace(OutputFolder))
        {
            return false;
        }

        try
        {
            return Directory.Exists(ResolveSaveFolder(create: false));
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    [RelayCommand]
    private async Task BrowseFolderAsync()
    {
        if (PickFolderAsync is null)
        {
            StatusMessage = "Folder picker is not available.";
            return;
        }

        try
        {
            var folders = await PickFolderAsync();
            var folder = folders.FirstOrDefault();
            if (folder is null)
            {
                return;
            }

            var localPath = folder.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(localPath))
            {
                StatusMessage = "Could not resolve the selected folder path.";
                return;
            }

            OutputFolder = localPath;
            StatusMessage = $"Parent folder set to {OutputFolder}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not choose a folder: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task PasteStyledTextAsync()
    {
        if (ReadClipboardAsync is null)
        {
            StatusMessage = "Clipboard access is not available.";
            return;
        }

        try
        {
            var (html, plain) = await ReadClipboardAsync();
            if (string.IsNullOrWhiteSpace(html) && string.IsNullOrWhiteSpace(plain))
            {
                StatusMessage = "Clipboard is empty. Copy resume text, then paste here.";
                return;
            }

            EditorText = !string.IsNullOrWhiteSpace(plain) ? plain! : html!;
            _document = ClipboardHtmlParser.Parse(html, plain);
            if (string.IsNullOrWhiteSpace(FileName))
            {
                FileName = "Francisco.pdf";
            }

            StatusMessage = ResumeMarkdownParser.LooksLikeResume(EditorText)
                ? "Resume content pasted. You can edit it, then Preview or Generate PDF."
                : "Content pasted. You can edit it, then Preview or Generate PDF.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Paste failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task PasteJobDescriptionAsync()
    {
        if (ReadClipboardAsync is null)
        {
            StatusMessage = "Clipboard access is not available.";
            return;
        }

        try
        {
            var (html, plain) = await ReadClipboardAsync();
            var text = !string.IsNullOrWhiteSpace(plain) ? plain : html;
            if (string.IsNullOrWhiteSpace(text))
            {
                StatusMessage = "Clipboard is empty. Copy the job description, then paste here.";
                return;
            }

            JobDescriptionText = text;
            StatusMessage = "Job description pasted. It is saved as a .txt file when you generate the PDF.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Paste failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void ClearContent()
    {
        EditorText = string.Empty;
        _document = new StyledDocument();
        LastSavedPath = string.Empty;
        LastSavedFolder = string.Empty;
        StatusMessage = "Resume cleared. Paste or type resume text to begin again.";
    }

    [RelayCommand]
    private void ClearJobDescription()
    {
        JobDescriptionText = string.Empty;
        StatusMessage = "Job description cleared.";
    }

    [RelayCommand]
    private void ClearAll()
    {
        EditorText = string.Empty;
        _document = new StyledDocument();
        JobDescriptionText = string.Empty;
        FolderName = string.Empty;
        LastSavedPath = string.Empty;
        LastSavedFolder = string.Empty;
        HasLastSavedPath = false;
        StatusMessage = "Paste or type resume text, then Preview or Generate PDF.";
    }

    [RelayCommand]
    private void GeneratePdf()
    {
        string path;
        string saveFolder;
        var folderExisted = FolderAlreadyExists;
        try
        {
            saveFolder = ResolveSaveFolder(create: true);
            path = ExportCurrentPdf(saveFolder, FileName);
            LastSavedPath = path;
            // Ensure UI flags update even if path string is unchanged on overwrite.
            HasLastSavedPath = File.Exists(path);
            LastSavedFolder = Path.GetDirectoryName(path) ?? string.Empty;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not generate PDF: {ex.Message}";
            return;
        }

        try
        {
            var txtPath = WriteJobDescription(saveFolder, path);
            var saved = txtPath is null
                ? "PDF saved. Use Open PDF or Open folder in the Export panel."
                : $"PDF saved. Job description saved to {txtPath}";
            StatusMessage = folderExisted
                ? $"Saved into the existing folder. {saved}"
                : saved;
        }
        catch (Exception ex)
        {
            StatusMessage = $"PDF saved, but the job description could not be saved: {ex.Message}";
        }
    }

    [RelayCommand]
    private void PreviewPdf()
    {
        try
        {
            var previewDir = Path.Combine(Path.GetTempPath(), "CV-Ivan", "preview");
            var previewName = string.IsNullOrWhiteSpace(FileName) ? "Francisco.pdf" : FileName;
            var path = ExportCurrentPdf(previewDir, previewName);
            OpenPdf(path);
            StatusMessage = "Preview opened in your PDF viewer.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not open preview: {ex.Message}";
        }
    }

    // Public so the window can call these from Click handlers.
    // Avalonia disables Button when ICommand.CanExecute is false; Click avoids that.
    public void OpenSavedPdf()
    {
        if (string.IsNullOrWhiteSpace(LastSavedPath) || !File.Exists(LastSavedPath))
        {
            StatusMessage = "No saved PDF to open yet.";
            return;
        }

        try
        {
            OpenPdf(LastSavedPath);
            StatusMessage = $"Opened {LastSavedPath}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not open PDF: {ex.Message}";
        }
    }

    public void OpenSavedFolder()
    {
        var folder = !string.IsNullOrWhiteSpace(LastSavedFolder)
            ? LastSavedFolder
            : (!string.IsNullOrWhiteSpace(LastSavedPath) ? Path.GetDirectoryName(LastSavedPath) : null);

        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            StatusMessage = "No saved folder to open yet.";
            return;
        }

        try
        {
            OpenFolder(folder);
            StatusMessage = $"Opened folder {folder}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not open folder: {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenLastSaved() => OpenSavedPdf();

    [RelayCommand]
    private void OpenLastSavedFolder() => OpenSavedFolder();

    private string ResolveSaveFolder(bool create)
    {
        if (string.IsNullOrWhiteSpace(OutputFolder))
        {
            throw new InvalidOperationException("Choose a parent output folder first.");
        }

        var folder = OutputFolder.Trim();
        if (!string.IsNullOrWhiteSpace(FolderName))
        {
            var safeFolder = FolderName.Trim();
            foreach (var c in Path.GetInvalidFileNameChars())
            {
                safeFolder = safeFolder.Replace(c, '_');
            }

            folder = Path.Combine(folder, safeFolder);
        }

        if (create)
        {
            Directory.CreateDirectory(folder);
        }

        return folder;
    }

    private string? WriteJobDescription(string folder, string pdfPath)
    {
        var text = JobDescriptionText ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var path = Path.Combine(folder, "job-description.txt");
        File.WriteAllText(path, text);
        return path;
    }

    private string ExportCurrentPdf(string folder, string name)
    {
        var text = EditorText ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("There is no content to export. Paste or type text first.");
        }

        var pdfName = string.IsNullOrWhiteSpace(name) ? "Francisco.pdf" : name;

        if (ResumeMarkdownParser.LooksLikeResume(text))
        {
            var resume = ResumeMarkdownParser.Parse(text);
            return ResumePdfExporter.Export(resume, folder, pdfName);
        }

        if (!_document.IsEmpty)
        {
            return StyledPdfExporter.Export(_document, folder, pdfName);
        }

        var fallback = ResumeMarkdownParser.Parse(text);
        return ResumePdfExporter.Export(fallback, folder, pdfName);
    }

    private static void OpenPdf(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
            return;
        }

        if (OperatingSystem.IsMacOS())
        {
            Process.Start("open", path);
            return;
        }

        Process.Start("xdg-open", path);
    }

    private static void OpenFolder(string folder)
    {
        // Opening the folder path with UseShellExecute works reliably on Windows.
        if (OperatingSystem.IsWindows())
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = folder,
                UseShellExecute = true
            });
            return;
        }

        if (OperatingSystem.IsMacOS())
        {
            Process.Start("open", folder);
            return;
        }

        Process.Start("xdg-open", folder);
    }

    private static string GetDefaultOutputFolder()
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(documents))
        {
            documents = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        return Path.Combine(documents, "CV-Ivan");
    }
}
