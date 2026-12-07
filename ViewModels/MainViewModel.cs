using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StyledTextToPdf.Models;
using StyledTextToPdf.Services;

namespace StyledTextToPdf.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private StyledDocument _document = new();

    [ObservableProperty] private string _outputFolder = GetDefaultOutputFolder();
    [ObservableProperty] private string _fileName = $"styled-text-{DateTime.Now:yyyyMMdd-HHmmss}.pdf";
    [ObservableProperty] private string _statusMessage = "Paste styled text from Word, a browser, or another editor.";
    [ObservableProperty] private bool _hasContent;
    [ObservableProperty] private string _lastSavedPath = string.Empty;

    public ObservableCollection<PreviewParagraph> PreviewParagraphs { get; } = [];
    public Func<Task<IReadOnlyList<IStorageFolder>>>? PickFolderAsync { get; set; }
    public Func<Task<(string? Html, string? Plain)>>? ReadClipboardAsync { get; set; }

    [RelayCommand]
    private async Task BrowseFolderAsync()
    {
        if (PickFolderAsync is null) { StatusMessage = "Folder picker is not available."; return; }
        try
        {
            var folder = (await PickFolderAsync()).FirstOrDefault();
            if (folder is null) return;
            var localPath = folder.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(localPath)) { StatusMessage = "Could not resolve the selected folder path."; return; }
            OutputFolder = localPath;
            StatusMessage = $"Output folder set to {OutputFolder}";
        }
        catch (Exception ex) { StatusMessage = $"Could not choose a folder: {ex.Message}"; }
    }

    [RelayCommand]
    private async Task PasteStyledTextAsync()
    {
        if (ReadClipboardAsync is null) { StatusMessage = "Clipboard access is not available."; return; }
        try
        {
            var (html, plain) = await ReadClipboardAsync();
            if (string.IsNullOrWhiteSpace(html) && string.IsNullOrWhiteSpace(plain))
            { StatusMessage = "Clipboard is empty."; return; }

            _document = ClipboardHtmlParser.Parse(html, plain);
            RefreshPreview();
            FileName = $"styled-text-{DateTime.Now:yyyyMMdd-HHmmss}.pdf";
            StatusMessage = html is null
                ? "Pasted as plain text."
                : "Styled text pasted. Review the preview, then generate the PDF.";
        }
        catch (Exception ex) { StatusMessage = $"Paste failed: {ex.Message}"; }
    }

    [RelayCommand]
    private void ClearContent()
    {
        _document = new();
        RefreshPreview();
        LastSavedPath = string.Empty;
        StatusMessage = "Content cleared.";
    }

    [RelayCommand]
    private void GeneratePdf()
    {
        try
        {
            LastSavedPath = StyledPdfExporter.Export(_document, OutputFolder, FileName);
            StatusMessage = $"PDF saved to {LastSavedPath}";
        }
        catch (Exception ex) { StatusMessage = $"Could not generate PDF: {ex.Message}"; }
    }

    [RelayCommand]
    private void LoadSample()
    {
        _document = ClipboardHtmlParser.Parse("""
            <html><body><!--StartFragment-->
            <h1 style="color:#0F3D68">Quarterly Summary</h1>
            <p>This paragraph has <b>bold</b>, <i>italic</i>, and <u>underlined</u> text.</p>
            <p style="text-align:center">Centered with <span style="color:#B23A48; font-size:16pt">accent</span>.</p>
            <!--EndFragment--></body></html>
            """, "Quarterly Summary");
        RefreshPreview();
        FileName = $"styled-text-{DateTime.Now:yyyyMMdd-HHmmss}.pdf";
        StatusMessage = "Sample styled document loaded.";
    }

    private void RefreshPreview()
    {
        PreviewParagraphs.Clear();
        foreach (var paragraph in _document.Paragraphs)
        {
            var preview = new PreviewParagraph
            {
                Alignment = paragraph.Alignment switch
                {
                    "Center" => TextAlignment.Center,
                    "Right" => TextAlignment.Right,
                    _ => TextAlignment.Left
                }
            };
            foreach (var run in paragraph.Runs)
            {
                preview.Inlines.Add(new PreviewRun
                {
                    Text = string.IsNullOrEmpty(run.Text) ? " " : run.Text,
                    Bold = run.Bold, Italic = run.Italic, Underline = run.Underline,
                    FontSize = run.FontSize, Foreground = ParseBrush(run.ForegroundHex)
                });
            }
            PreviewParagraphs.Add(preview);
        }
        HasContent = !_document.IsEmpty;
    }

    private static IBrush ParseBrush(string hex)
    {
        try { return Brush.Parse(hex); } catch { return Brushes.Black; }
    }

    private static string GetDefaultOutputFolder()
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(documents))
            documents = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(documents, "StyledTextToPdf");
    }
}

public sealed class PreviewParagraph
{
    public TextAlignment Alignment { get; init; } = TextAlignment.Left;
    public List<PreviewRun> Inlines { get; } = [];
}

public sealed class PreviewRun
{
    public string Text { get; init; } = string.Empty;
    public bool Bold { get; init; }
    public bool Italic { get; init; }
    public bool Underline { get; init; }
    public double FontSize { get; init; } = 12;
    public IBrush Foreground { get; init; } = Brushes.Black;
}