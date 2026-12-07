namespace StyledTextToPdf.Models;

public sealed class StyledDocument
{
    public List<TextParagraph> Paragraphs { get; init; } = [];

    public bool IsEmpty =>
        Paragraphs.Count == 0 ||
        Paragraphs.All(p => p.Runs.Count == 0 || p.Runs.All(r => string.IsNullOrWhiteSpace(r.Text)));

    public static StyledDocument FromPlainText(string text)
    {
        var document = new StyledDocument();
        foreach (var line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            document.Paragraphs.Add(new TextParagraph { Runs = [new TextRun { Text = line }] });
        }
        return document;
    }
}