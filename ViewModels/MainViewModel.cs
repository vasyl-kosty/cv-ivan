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
    private string _outputFolder = GetDefaultOutputFolder();

    [ObservableProperty]
    private string _fileName = $"resume-{DateTime.Now:yyyyMMdd-HHmmss}.pdf";

    [ObservableProperty]
    private string _statusMessage = "Paste or type resume text, then Preview or Generate PDF.";

    [ObservableProperty]
    private string _editorText = string.Empty;

    [ObservableProperty]
    private bool _hasContent;

    [ObservableProperty]
    private string _lastSavedPath = string.Empty;

    public Func<Task<IReadOnlyList<IStorageFolder>>>? PickFolderAsync { get; set; }
    public Func<Task<(string? Html, string? Plain)>>? ReadClipboardAsync { get; set; }

    partial void OnEditorTextChanged(string value)
    {
        HasContent = !string.IsNullOrWhiteSpace(value);
        _document = StyledDocument.FromPlainText(value ?? string.Empty);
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
            StatusMessage = $"Output folder set to {OutputFolder}";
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
            FileName = $"resume-{DateTime.Now:yyyyMMdd-HHmmss}.pdf";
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
    private void ClearContent()
    {
        EditorText = string.Empty;
        _document = new StyledDocument();
        LastSavedPath = string.Empty;
        StatusMessage = "Content cleared. Paste or type resume text to begin again.";
    }

    [RelayCommand]
    private void GeneratePdf()
    {
        try
        {
            var path = ExportCurrentPdf(OutputFolder, FileName);
            LastSavedPath = path;
            StatusMessage = $"PDF saved to {path}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not generate PDF: {ex.Message}";
        }
    }

    [RelayCommand]
    private void PreviewPdf()
    {
        try
        {
            var previewDir = Path.Combine(Path.GetTempPath(), "CV-Ivan", "preview");
            var previewName = $"preview-{DateTime.Now:yyyyMMdd-HHmmss}.pdf";
            var path = ExportCurrentPdf(previewDir, previewName);
            OpenPdf(path);
            StatusMessage = $"Preview opened: {path}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not open preview: {ex.Message}";
        }
    }

    private string ExportCurrentPdf(string folder, string name)
    {
        var text = EditorText ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("There is no content to export. Paste or type text first.");
        }

        if (ResumeMarkdownParser.LooksLikeResume(text))
        {
            var resume = ResumeMarkdownParser.Parse(text);
            return ResumePdfExporter.Export(resume, folder, name);
        }

        if (!_document.IsEmpty)
        {
            return StyledPdfExporter.Export(_document, folder, name);
        }

        var fallback = ResumeMarkdownParser.Parse(text);
        return ResumePdfExporter.Export(fallback, folder, name);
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
