namespace StyledTextToPdf.Models;

public sealed class TextRun
{
    public string Text { get; init; } = string.Empty;
    public bool Bold { get; init; }
    public bool Italic { get; init; }
    public bool Underline { get; init; }
    public double FontSize { get; init; } = 12;
    public string FontFamily { get; init; } = "Segoe UI";
    public string ForegroundHex { get; init; } = "#1A1A1A";
}