namespace StyledTextToPdf.Models;

public sealed class TextParagraph
{
    public List<TextRun> Runs { get; init; } = [];
    public string Alignment { get; init; } = "Left";
}