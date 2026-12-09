using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using StyledTextToPdf.Models;

namespace StyledTextToPdf.Services;

/// <summary>
/// Renders a resume PDF matching the Francisco reference style:
/// Arial, gray name/section headers, centered contact, skill bullets,
/// work-history company/location and title/dates on opposing sides.
/// </summary>
public static class ResumePdfExporter
{
    private const string HeaderGray = "#666666";
    private const string LinkBlue = "#0000FF";
    private const string RuleGray = "#B7B7B7";
    private const float Margin = 54f;
    private const float BodySize = 11f;
    private const float SectionSize = 14f;
    private const float NameSize = 18f;
    private const float HeadlineSize = 12f;

    static ResumePdfExporter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static string Export(ResumeDocument resume, string outputFolder, string? fileName = null)
    {
        if (string.IsNullOrWhiteSpace(outputFolder))
        {
            throw new InvalidOperationException("Choose an output folder first.");
        }

        Directory.CreateDirectory(outputFolder);

        var safeName = string.IsNullOrWhiteSpace(fileName)
            ? $"resume-{DateTime.Now:yyyyMMdd-HHmmss}.pdf"
            : fileName.Trim();
        if (!safeName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            safeName += ".pdf";
        }

        foreach (var c in Path.GetInvalidFileNameChars())
        {
            safeName = safeName.Replace(c, '_');
        }

        var path = Path.Combine(outputFolder, safeName);
        var font = ResolveFont();

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(Margin);
                page.DefaultTextStyle(x => x.FontFamily(font).FontSize(BodySize).FontColor(Colors.Black));

                page.Content().Column(column =>
                {
                    if (!string.IsNullOrWhiteSpace(resume.Name))
                    {
                        column.Item().Text(resume.Name)
                            .FontFamily(font).FontSize(NameSize).Bold().FontColor(HeaderGray)
                            .AlignCenter();
                    }

                    if (!string.IsNullOrWhiteSpace(resume.Headline))
                    {
                        column.Item().PaddingTop(2).Text(resume.Headline)
                            .FontFamily(font).FontSize(HeadlineSize).Bold().FontColor(Colors.Black)
                            .AlignCenter();
                    }

                    if (resume.ContactParts.Count > 0)
                    {
                        var primary = resume.ContactParts
                            .Where(p => !p.Text.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                            .ToList();
                        var urls = resume.ContactParts
                            .Where(p => p.Text.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                            .ToList();

                        if (primary.Count > 0)
                        {
                            column.Item().PaddingTop(4).Text(text =>
                            {
                                text.AlignCenter();
                                WriteContactLine(text, primary, font);
                            });
                        }

                        if (urls.Count > 0)
                        {
                            column.Item().Text(text =>
                            {
                                text.AlignCenter();
                                WriteContactLine(text, urls, font);
                            });
                        }
                    }

                    column.Item().PaddingTop(10).PaddingBottom(8)
                        .LineHorizontal(0.8f).LineColor(RuleGray);

                    for (var s = 0; s < resume.Sections.Count; s++)
                    {
                        var section = resume.Sections[s];
                        if (s > 0)
                        {
                            column.Item().PaddingTop(8).PaddingBottom(6)
                                .LineHorizontal(0.8f).LineColor(RuleGray);
                        }

                        column.Item().PaddingBottom(6).Text(section.Title.ToUpperInvariant())
                            .FontFamily(font).FontSize(SectionSize).Bold().FontColor(HeaderGray);

                        foreach (var block in section.Blocks)
                        {
                            switch (block)
                            {
                                case ParagraphBlock para:
                                    column.Item().PaddingBottom(6).Text(t => WriteRuns(t, para.Runs, font));
                                    break;

                                case SkillBlock skill:
                                    column.Item().PaddingBottom(4).Row(row =>
                                    {
                                        row.ConstantItem(14).Text("•").FontSize(BodySize).Bold();
                                        row.RelativeItem().Text(t =>
                                        {
                                            t.Span(skill.Category).FontFamily(font).FontSize(BodySize).Bold();
                                            if (skill.DetailRuns.Count > 0)
                                            {
                                                t.Span("  ").FontFamily(font).FontSize(BodySize);
                                                WriteRuns(t, skill.DetailRuns, font, leadingBold: false);
                                            }
                                        });
                                    });
                                    break;

                                case JobBlock job:
                                    WriteSplitLine(column, job.Company, job.Location, font, leftBold: true, paddingTop: 10, paddingBottom: 4);
                                    if (!string.IsNullOrWhiteSpace(job.Title) || !string.IsNullOrWhiteSpace(job.Dates))
                                    {
                                        WriteSplitLine(column, job.Title, job.Dates, font, leftBold: true, paddingTop: 6, paddingBottom: 6);
                                    }

                                    foreach (var bullet in job.Bullets)
                                    {
                                        column.Item().PaddingTop(3).Row(row =>
                                        {
                                            row.ConstantItem(14).Text("–").FontSize(BodySize);
                                            row.RelativeItem().Text(t => WriteRuns(t, bullet, font));
                                        });
                                    }

                                    break;

                                case EducationBlock edu:
                                    column.Item().PaddingTop(2).Text(edu.Degree)
                                        .FontFamily(font).FontSize(BodySize).Bold();
                                    if (!string.IsNullOrWhiteSpace(edu.School))
                                    {
                                        column.Item().Text(edu.School)
                                            .FontFamily(font).FontSize(BodySize);
                                    }

                                    if (!string.IsNullOrWhiteSpace(edu.Dates))
                                    {
                                        column.Item().Text(edu.Dates)
                                            .FontFamily(font).FontSize(BodySize);
                                    }

                                    break;
                            }
                        }
                    }
                });
            });
        }).GeneratePdf(path);

        return path;
    }

    private static void WriteSplitLine(
        ColumnDescriptor column,
        string? left,
        string? right,
        string font,
        bool leftBold,
        float paddingTop,
        float paddingBottom)
    {
        left ??= string.Empty;
        right ??= string.Empty;
        if (string.IsNullOrWhiteSpace(left) && string.IsNullOrWhiteSpace(right))
        {
            return;
        }

        column.Item().PaddingTop(paddingTop).PaddingBottom(paddingBottom).Row(row =>
        {
            row.RelativeItem().PaddingRight(8).Text(text =>
            {
                var span = text.Span(left).FontFamily(font).FontSize(BodySize);
                if (leftBold)
                {
                    span.Bold();
                }
            });

            if (!string.IsNullOrWhiteSpace(right))
            {
                row.ConstantItem(180).AlignRight().Text(text =>
                {
                    text.AlignRight();
                    text.Span(right).FontFamily(font).FontSize(BodySize);
                });
            }
        });
    }

    private static void WriteContactLine(TextDescriptor text, List<ContactPart> parts, string font)
    {
        for (var i = 0; i < parts.Count; i++)
        {
            if (i > 0)
            {
                text.Span("  |  ").FontFamily(font).FontSize(BodySize).FontColor(Colors.Black);
            }

            var part = parts[i];
            var span = text.Span(part.Text).FontFamily(font).FontSize(BodySize);
            if (part.IsLink)
            {
                span.FontColor(LinkBlue).Underline();
            }
            else
            {
                span.FontColor(Colors.Black);
            }
        }
    }

    private static void WriteRuns(TextDescriptor text, List<InlineRun> runs, string font, bool leadingBold = false)
    {
        _ = leadingBold;
        foreach (var run in runs)
        {
            if (string.IsNullOrEmpty(run.Text)) continue;
            var span = text.Span(run.Text).FontFamily(font).FontSize(BodySize).FontColor(Colors.Black);
            if (run.Bold)
            {
                span.Bold();
            }
        }
    }

    private static string ResolveFont()
    {
        // Prefer Cambria like the reference PDF; fall back for non-Windows.
        foreach (var candidate in new[] { "Arial", "Helvetica", "Liberation Sans", "DejaVu Sans" })
        {
            try
            {
                if (FontAvailable(candidate))
                {
                    return candidate;
                }
            }
            catch
            {
                // continue
            }
        }

        return "Arial";
    }

    private static bool FontAvailable(string family)
    {
        var windir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        if (!string.IsNullOrWhiteSpace(windir) && Directory.Exists(windir))
        {
            var files = Directory.GetFiles(windir, "*.ttf")
                .Concat(Directory.GetFiles(windir, "*.TTF"))
                .Concat(Directory.GetFiles(windir, "*.ttc"));
            if (files.Any(f => Path.GetFileNameWithoutExtension(f).Contains(family.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)
                               || Path.GetFileNameWithoutExtension(f).Contains(family, StringComparison.OrdinalIgnoreCase)
                               || Path.GetFileName(f).Contains(family.Split(' ')[0], StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if (family.Equals("Arial", StringComparison.OrdinalIgnoreCase)
                && (File.Exists(Path.Combine(windir, "arial.ttf"))
                    || File.Exists(Path.Combine(windir, "Arial.ttf"))))
            {
                return true;
            }
        }

        var linuxPaths = new[]
        {
            "/usr/share/fonts",
            "/usr/local/share/fonts",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".fonts")
        };
        foreach (var root in linuxPaths.Where(Directory.Exists))
        {
            if (Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Any(f => Path.GetFileName(f).Contains(family.Split(' ')[0], StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        if (OperatingSystem.IsWindows() && family is "Arial" or "Helvetica")
        {
            return true;
        }

        return family is "Liberation Sans" or "DejaVu Sans";
    }
}
