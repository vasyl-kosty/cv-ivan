using System.Text.RegularExpressions;
using StyledTextToPdf.Models;

namespace StyledTextToPdf.Services;

/// <summary>
/// Parses resume markdown (and light HTML) into a structured resume model.
/// </summary>
public static class ResumeMarkdownParser
{
    private static readonly Regex Heading1 = new(@"^#\s+(.+)$", RegexOptions.Compiled);
    private static readonly Regex Heading2 = new(@"^##\s+(.+)$", RegexOptions.Compiled);
    private static readonly Regex Heading3 = new(@"^###\s+(.+)$", RegexOptions.Compiled);
    private static readonly Regex Hr = new(@"^_{3,}$|^-{3,}$|^\*{3,}$", RegexOptions.Compiled);
    private static readonly Regex Bullet = new(@"^[-*•]\s+(.+)$", RegexOptions.Compiled);
    private static readonly Regex SkillLine = new(@"^\*\*(.+?):\*\*\s*(.+)$", RegexOptions.Compiled);
    private static readonly Regex BoldTitleLine = new(@"^\*\*(.+)\*\*\s*$", RegexOptions.Compiled);
    private static readonly Regex Email = new(@"[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Url = new(@"https?://\S+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CompanyLoc = new(@"^(.+?)\s*[—–-]\s*(.+)$", RegexOptions.Compiled);
    private static readonly Regex DateRange = new(
        @"^(?:(January|February|March|April|May|June|July|August|September|October|November|December)\s+\d{4}\s*[–-]\s*(?:Present|(?:January|February|March|April|May|June|July|August|September|October|November|December)\s+\d{4})|\d{2}/\d{4}\s*-\s*(?:Present|\d{2}/\d{4})|\d{4}\s*[–-]\s*(?:Present|\d{4}))$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool LooksLikeResume(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim();
        return t.Contains("PROFESSIONAL SUMMARY", StringComparison.OrdinalIgnoreCase)
               || t.Contains("CAREER SUMMARY", StringComparison.OrdinalIgnoreCase)
               || t.Contains("WORK HISTORY", StringComparison.OrdinalIgnoreCase)
               || t.Contains("PROFESSIONAL EXPERIENCE", StringComparison.OrdinalIgnoreCase)
               || (Heading1.IsMatch(t.Split('\n')[0].Trim()) && t.Contains("##"));
    }

    public static ResumeDocument Parse(string markdown)
    {
        var text = Normalize(markdown);
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var resume = new ResumeDocument();
        ResumeSection? current = null;
        JobBlock? currentJob = null;
        var headerMode = true;
        var headerLines = new List<string>();

        void EnsureSection(string title)
        {
            currentJob = null;
            current = new ResumeSection { Title = CanonicalSection(title) };
            resume.Sections.Add(current);
            headerMode = false;
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var raw = lines[i];
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line) || Hr.IsMatch(line))
            {
                continue;
            }

            var h1 = Heading1.Match(line);
            if (h1.Success && string.IsNullOrWhiteSpace(resume.Name))
            {
                resume.Name = StripMd(h1.Groups[1].Value).ToUpperInvariant();
                continue;
            }

            var h2 = Heading2.Match(line);
            if (h2.Success)
            {
                EnsureSection(StripMd(h2.Groups[1].Value));
                continue;
            }

            if (headerMode)
            {
                headerLines.Add(line);
                // End header once we hit a blank+section pattern later; also if many header lines collected
                continue;
            }

            // Experience company heading
            var h3 = Heading3.Match(line);
            if (h3.Success)
            {
                var companyLine = StripMd(h3.Groups[1].Value);
                currentJob = new JobBlock();
                var m = CompanyLoc.Match(companyLine);
                if (m.Success)
                {
                    currentJob.Company = m.Groups[1].Value.Trim();
                    currentJob.Location = m.Groups[2].Value.Trim();
                }
                else
                {
                    currentJob.Company = companyLine;
                }

                current?.Blocks.Add(currentJob);
                continue;
            }

            if (current is null)
            {
                continue;
            }

            var skill = SkillLine.Match(line);
            if (skill.Success && IsSkillsSection(current.Title))
            {
                currentJob = null;
                current.Blocks.Add(new SkillBlock
                {
                    Category = StripMd(skill.Groups[1].Value).Trim(),
                    DetailRuns = ParseInlines(skill.Groups[2].Value.Trim())
                });
                continue;
            }

            var bullet = Bullet.Match(line);
            if (bullet.Success)
            {
                var content = bullet.Groups[1].Value.Trim();
                var skillBullet = SkillLine.Match($"**{content}"); // no
                // Skills sometimes as "- **Cat:** details" already handled by SkillLine on full line
                var skillInline = Regex.Match(content, @"^\*\*(.+?):\*\*\s*(.+)$");
                if (skillInline.Success && IsSkillsSection(current.Title))
                {
                    current.Blocks.Add(new SkillBlock
                    {
                        Category = StripMd(skillInline.Groups[1].Value).Trim(),
                        DetailRuns = ParseInlines(skillInline.Groups[2].Value.Trim())
                    });
                    continue;
                }

                if (currentJob is not null)
                {
                    currentJob.Bullets.Add(ParseInlines(content));
                }
                else if (IsSkillsSection(current.Title))
                {
                    // "- Category details" without bold colon
                    var parts = content.Split(':', 2);
                    if (parts.Length == 2)
                    {
                        current.Blocks.Add(new SkillBlock
                        {
                            Category = StripMd(parts[0]).Trim(),
                            DetailRuns = ParseInlines(parts[1].Trim())
                        });
                    }
                    else
                    {
                        current.Blocks.Add(new ParagraphBlock { Runs = ParseInlines(content) });
                    }
                }
                else
                {
                    current.Blocks.Add(new ParagraphBlock { Runs = ParseInlines("– " + content) });
                }

                continue;
            }

            var boldOnly = BoldTitleLine.Match(line);
            if (boldOnly.Success && currentJob is not null && string.IsNullOrWhiteSpace(currentJob.Title))
            {
                currentJob.Title = StripMd(boldOnly.Groups[1].Value).Trim();
                // peek next non-empty for dates
                for (var j = i + 1; j < lines.Length; j++)
                {
                    var peek = lines[j].Trim();
                    if (string.IsNullOrWhiteSpace(peek)) continue;
                    if (DateRange.IsMatch(StripMd(peek)) || peek.Contains('–') || peek.Contains('-') && Regex.IsMatch(peek, @"\d{4}"))
                    {
                        if (!Heading2.IsMatch(peek) && !Heading3.IsMatch(peek) && !Bullet.IsMatch(peek))
                        {
                            currentJob.Dates = StripMd(peek);
                            i = j;
                        }
                    }
                    break;
                }

                continue;
            }

            if (IsEducationSection(current.Title))
            {
                // Degree line
                if (boldOnly.Success || line.StartsWith("**"))
                {
                    var edu = new EducationBlock { Degree = StripMd(line) };
                    // school next, dates next
                    for (var j = i + 1; j < Math.Min(i + 4, lines.Length); j++)
                    {
                        var peek = lines[j].Trim();
                        if (string.IsNullOrWhiteSpace(peek) || Heading2.IsMatch(peek)) break;
                        if (DateRange.IsMatch(StripMd(peek)) || Regex.IsMatch(peek, @"^\d{4}\s*[–-]\s*\d{4}$"))
                        {
                            edu.Dates = StripMd(peek);
                            i = j;
                            break;
                        }

                        if (string.IsNullOrWhiteSpace(edu.School) && !peek.StartsWith("#") && !Bullet.IsMatch(peek))
                        {
                            edu.School = StripMd(peek);
                            i = j;
                        }
                    }

                    current.Blocks.Add(edu);
                    continue;
                }
            }

            // Job title without being inside job yet after company — handled above
            if (currentJob is not null && string.IsNullOrWhiteSpace(currentJob.Title) && boldOnly.Success)
            {
                currentJob.Title = StripMd(boldOnly.Groups[1].Value);
                continue;
            }

            // Regular paragraph
            currentJob = null;
            current.Blocks.Add(new ParagraphBlock { Runs = ParseInlines(line) });
        }

        // Parse header lines collected before first ##
        ParseHeader(resume, headerLines);

        // If name still empty, try first header line
        if (string.IsNullOrWhiteSpace(resume.Name) && headerLines.Count > 0)
        {
            resume.Name = StripMd(headerLines[0]).Trim('#', ' ').ToUpperInvariant();
        }

        return resume;
    }

    private static void ParseHeader(ResumeDocument resume, List<string> headerLines)
    {
        foreach (var line in headerLines)
        {
            if (Heading1.IsMatch(line)) continue;
            var clean = StripMd(line);

            if (string.IsNullOrWhiteSpace(resume.Headline)
                && (line.StartsWith("**") || clean.Contains("Engineer") || clean.Contains("Developer") || clean.Contains('|')))
            {
                // headline if not contact-like
                if (!Email.IsMatch(clean) && !clean.Contains("linkedin", StringComparison.OrdinalIgnoreCase) && !clean.StartsWith("http"))
                {
                    if (!clean.Contains('@') && CountDigits(clean) < 8)
                    {
                        // Could be headline or location
                        if (clean.Contains("Engineer") || clean.Contains("Developer") || clean.Contains("Scientist") || line.StartsWith("**"))
                        {
                            resume.Headline = clean.Trim();
                            continue;
                        }
                    }
                }
            }

            if (Email.IsMatch(clean) || Url.IsMatch(clean) || clean.Contains('|') || clean.Contains('@') || LooksLikePhone(clean) || LooksLikeLocation(clean))
            {
                resume.ContactParts.AddRange(SplitContact(clean));
                continue;
            }

            if (string.IsNullOrWhiteSpace(resume.Headline))
            {
                resume.Headline = clean;
            }
            else
            {
                resume.ContactParts.AddRange(SplitContact(clean));
            }
        }
    }

    private static List<ContactPart> SplitContact(string line)
    {
        var parts = line.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var result = new List<ContactPart>();
        foreach (var part in parts)
        {
            var isLink = Email.IsMatch(part) || Url.IsMatch(part);
            result.Add(new ContactPart { Text = part, IsLink = isLink });
        }

        return result;
    }

    private static List<InlineRun> ParseInlines(string text)
    {
        var runs = new List<InlineRun>();
        // support **bold**
        var rx = new Regex(@"\*\*(.+?)\*\*", RegexOptions.Singleline);
        var idx = 0;
        foreach (Match m in rx.Matches(text))
        {
            if (m.Index > idx)
            {
                runs.Add(new InlineRun { Text = text[idx..m.Index] });
            }

            runs.Add(new InlineRun { Text = m.Groups[1].Value, Bold = true });
            idx = m.Index + m.Length;
        }

        if (idx < text.Length)
        {
            runs.Add(new InlineRun { Text = text[idx..] });
        }

        if (runs.Count == 0)
        {
            runs.Add(new InlineRun { Text = text });
        }

        return runs;
    }

    private static string Normalize(string markdown)
    {
        var t = markdown.Trim();
        // If HTML, strip tags lightly to text-ish markdown
        if (t.Contains("<html", StringComparison.OrdinalIgnoreCase) || t.Contains("<p>", StringComparison.OrdinalIgnoreCase))
        {
            t = Regex.Replace(t, @"<!--StartFragment-->|<!--EndFragment-->", "", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"</p\s*>", "\n\n", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"</h1\s*>", "\n", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"</h2\s*>", "\n", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"</h3\s*>", "\n", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"<h1[^>]*>", "# ", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"<h2[^>]*>", "## ", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"<h3[^>]*>", "### ", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"<li[^>]*>", "- ", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"</li\s*>", "\n", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"<(strong|b)[^>]*>", "**", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"</(strong|b)\s*>", "**", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"<[^>]+>", "");
            t = System.Net.WebUtility.HtmlDecode(t);
        }

        return t;
    }

    private static string StripMd(string s)
        => Regex.Replace(s, @"\*\*(.+?)\*\*", "$1").Trim();

    private static string CanonicalSection(string title)
    {
        var t = title.Trim();
        if (t.Contains("SUMMARY", StringComparison.OrdinalIgnoreCase)) return "CAREER SUMMARY";
        if (t.Contains("SKILL", StringComparison.OrdinalIgnoreCase)) return "SKILLS AND STRENGTHS";
        if (t.Contains("EXPERIENCE", StringComparison.OrdinalIgnoreCase) || t.Contains("HISTORY", StringComparison.OrdinalIgnoreCase))
            return "WORK HISTORY";
        if (t.Contains("EDUCATION", StringComparison.OrdinalIgnoreCase)) return "EDUCATION";
        return t.ToUpperInvariant();
    }

    private static bool IsSkillsSection(string title) =>
        title.Contains("SKILL", StringComparison.OrdinalIgnoreCase);

    private static bool IsEducationSection(string title) =>
        title.Contains("EDUCATION", StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikePhone(string s) => Regex.IsMatch(s, @"\+?\d[\d\s().-]{7,}\d");

    private static bool LooksLikeLocation(string s) =>
        Regex.IsMatch(s, @"\b(Mexico|United States|UK|United Kingdom|Australia|NSW|City|Mora)\b", RegexOptions.IgnoreCase)
        && !s.Contains("Engineer", StringComparison.OrdinalIgnoreCase);

    private static int CountDigits(string s) => s.Count(char.IsDigit);
}
