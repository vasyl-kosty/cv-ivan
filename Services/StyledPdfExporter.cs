using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using StyledTextToPdf.Models;

namespace StyledTextToPdf.Services;

public static class StyledPdfExporter
{
    static StyledPdfExporter() => QuestPDF.Settings.License = LicenseType.Community;

    public static string Export(StyledDocument document, string outputFolder, string? fileName = null)
    {
        if (document.IsEmpty) throw new InvalidOperationException("There is no content to export.");
        if (string.IsNullOrWhiteSpace(outputFolder)) throw new InvalidOperationException("Choose an output folder first.");

        Directory.CreateDirectory(outputFolder);
        var safeName = string.IsNullOrWhiteSpace(fileName)
            ? $"styled-text-{DateTime.Now:yyyyMMdd-HHmmss}.pdf"
            : fileName.Trim();
        if (!safeName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) safeName += ".pdf";
        foreach (var c in Path.GetInvalidFileNameChars()) safeName = safeName.Replace(c, '_');

        var path = Path.Combine(outputFolder, safeName);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(54);
                page.DefaultTextStyle(x => x.FontSize(12).FontColor(Colors.Grey.Darken4));
                page.Content().Column(column =>
                {
                    column.Spacing(8);
                    foreach (var paragraph in document.Paragraphs)
                    {
                        var item = column.Item();
                        item = paragraph.Alignment switch
                        {
                            "Center" => item.AlignCenter(),
                            "Right" => item.AlignRight(),
                            _ => item.AlignLeft()
                        };

                        item.Text(text =>
                        {
                            var wrote = false;
                            foreach (var run in paragraph.Runs)
                            {
                                if (string.IsNullOrEmpty(run.Text)) continue;
                                var span = text.Span(run.Text)
                                    .FontSize((float)Math.Clamp(run.FontSize, 8, 48))
                                    .FontColor(NormalizeColor(run.ForegroundHex));
                                if (run.Bold) span.Bold();
                                if (run.Italic) span.Italic();
                                if (run.Underline) span.Underline();
                                wrote = true;
                            }
                            if (!wrote) text.Span(" ");
                        });
                    }
                });
            });
        }).GeneratePdf(path);

        return path;
    }

    private static string NormalizeColor(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return Colors.Grey.Darken4;
        hex = hex.Trim();
        if (!hex.StartsWith('#')) hex = "#" + hex;
        return hex.Length is 7 or 9 ? hex : Colors.Grey.Darken4;
    }
}