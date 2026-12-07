using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using StyledTextToPdf.ViewModels;

namespace StyledTextToPdf.Views;

public partial class PreviewParagraphControl : UserControl
{
    public PreviewParagraphControl()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Rebuild();
    }

    private void Rebuild()
    {
        ParagraphText.Inlines?.Clear();
        if (DataContext is not PreviewParagraph paragraph) return;
        ParagraphText.TextAlignment = paragraph.Alignment;
        ParagraphText.Inlines ??= [];
        foreach (var run in paragraph.Inlines)
        {
            var inline = new Run(run.Text)
            {
                FontSize = run.FontSize,
                Foreground = run.Foreground,
                FontWeight = run.Bold ? FontWeight.Bold : FontWeight.Normal,
                FontStyle = run.Italic ? FontStyle.Italic : FontStyle.Normal,
            };
            if (run.Underline) inline.TextDecorations = TextDecorations.Underline;
            ParagraphText.Inlines.Add(inline);
        }
        if (ParagraphText.Inlines.Count == 0) ParagraphText.Inlines.Add(new Run(" "));
    }
}