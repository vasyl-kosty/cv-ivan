using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using StyledTextToPdf.Models;

namespace StyledTextToPdf.Services;

public static class ClipboardHtmlParser
{
    private static readonly Regex FragmentRegex = new(
        @"<!--StartFragment-->(.*)<!--EndFragment-->",
        RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly HashSet<string> BlockTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "li", "h1", "h2", "h3", "h4", "h5", "h6", "tr", "blockquote", "pre", "section", "article"
    };

    public static StyledDocument Parse(string? html, string? plainFallback = null)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.IsNullOrWhiteSpace(plainFallback)
                ? new StyledDocument()
                : StyledDocument.FromPlainText(plainFallback);
        }

        var fragment = ExtractFragment(html);
        var doc = new HtmlDocument();
        doc.LoadHtml(fragment);

        var body = doc.DocumentNode.SelectSingleNode("//body") ?? doc.DocumentNode;
        var paragraphs = new List<TextParagraph>();
        var currentRuns = new List<TextRun>();

        void FlushParagraph(string alignment = "Left")
        {
            if (currentRuns.Count == 0)
            {
                return;
            }

            paragraphs.Add(new TextParagraph
            {
                Runs = [.. currentRuns],
                Alignment = alignment
            });
            currentRuns = [];
        }

        Walk(body, new StyleState(), currentRuns, FlushParagraph, paragraphs);

        if (currentRuns.Count > 0)
        {
            FlushParagraph();
        }

        if (paragraphs.Count == 0 && !string.IsNullOrWhiteSpace(plainFallback))
        {
            return StyledDocument.FromPlainText(plainFallback);
        }

        if (paragraphs.Count == 0)
        {
            var text = WebUtility.HtmlDecode(body.InnerText ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(text))
            {
                return StyledDocument.FromPlainText(text);
            }
        }

        return new StyledDocument { Paragraphs = paragraphs };
    }

    private static string ExtractFragment(string html)
    {
        var match = FragmentRegex.Match(html);
        if (match.Success)
        {
            return match.Groups[1].Value;
        }

        // Windows CF_HTML often includes a header before the HTML payload.
        var htmlIndex = html.IndexOf("<html", StringComparison.OrdinalIgnoreCase);
        if (htmlIndex >= 0)
        {
            return html[htmlIndex..];
        }

        return html;
    }

    private static void Walk(
        HtmlNode node,
        StyleState state,
        List<TextRun> currentRuns,
        Action<string> flushParagraph,
        List<TextParagraph> paragraphs)
    {
        if (node.NodeType == HtmlNodeType.Text)
        {
            var text = NormalizeText(node.InnerText);
            if (text.Length > 0)
            {
                currentRuns.Add(state.ToRun(text));
            }

            return;
        }

        if (node.NodeType != HtmlNodeType.Element)
        {
            return;
        }

        var name = node.Name.ToLowerInvariant();
        if (name is "script" or "style" or "meta" or "head" or "title")
        {
            return;
        }

        if (name == "br")
        {
            flushParagraph(state.Alignment);
            return;
        }

        var next = state.Apply(node);
        var isBlock = BlockTags.Contains(name);

        if (isBlock && currentRuns.Count > 0)
        {
            flushParagraph(state.Alignment);
        }

        foreach (var child in node.ChildNodes)
        {
            Walk(child, next, currentRuns, flushParagraph, paragraphs);
        }

        if (isBlock)
        {
            if (currentRuns.Count == 0)
            {
                // Preserve empty visual paragraph breaks from blank block tags.
                paragraphs.Add(new TextParagraph
                {
                    Runs = [new TextRun { Text = string.Empty }],
                    Alignment = next.Alignment
                });
            }
            else
            {
                flushParagraph(next.Alignment);
            }
        }
    }

    private static string NormalizeText(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        var decoded = WebUtility.HtmlDecode(raw);
        // Collapse HTML whitespace except intentional newlines handled via block tags.
        decoded = Regex.Replace(decoded, @"[ \t\f\v]+", " ");
        decoded = decoded.Replace('\u00a0', ' ');
        return decoded;
    }

    private sealed class StyleState
    {
        public bool Bold { get; init; }
        public bool Italic { get; init; }
        public bool Underline { get; init; }
        public double FontSize { get; init; } = 12;
        public string FontFamily { get; init; } = "Segoe UI";
        public string ForegroundHex { get; init; } = "#1A1A1A";
        public string Alignment { get; init; } = "Left";

        public StyleState Apply(HtmlNode node)
        {
            var name = node.Name.ToLowerInvariant();
            var style = ParseStyle(node.GetAttributeValue("style", string.Empty));

            var bold = Bold || name is "b" or "strong" || HasFontWeightBold(style);
            var italic = Italic || name is "i" or "em" || style.GetValueOrDefault("font-style")?.Contains("italic", StringComparison.OrdinalIgnoreCase) == true;
            var underline = Underline || name == "u" || style.GetValueOrDefault("text-decoration")?.Contains("underline", StringComparison.OrdinalIgnoreCase) == true;

            var fontSize = FontSize;
            if (name is "h1") fontSize = 24;
            else if (name is "h2") fontSize = 20;
            else if (name is "h3") fontSize = 16;
            else if (TryParseFontSize(style.GetValueOrDefault("font-size"), out var parsedSize))
            {
                fontSize = parsedSize;
            }

            var fontFamily = FontFamily;
            if (style.TryGetValue("font-family", out var family) && !string.IsNullOrWhiteSpace(family))
            {
                fontFamily = family.Split(',')[0].Trim().Trim('\'', '"');
            }

            var color = ForegroundHex;
            if (style.TryGetValue("color", out var colorValue) && TryParseColor(colorValue, out var hex))
            {
                color = hex;
            }

            var alignment = Alignment;
            if (style.TryGetValue("text-align", out var align) && !string.IsNullOrWhiteSpace(align))
            {
                alignment = NormalizeAlignment(align);
            }
            else
            {
                var attrAlign = node.GetAttributeValue("align", string.Empty);
                if (!string.IsNullOrWhiteSpace(attrAlign))
                {
                    alignment = NormalizeAlignment(attrAlign);
                }
            }

            return new StyleState
            {
                Bold = bold,
                Italic = italic,
                Underline = underline,
                FontSize = fontSize,
                FontFamily = fontFamily,
                ForegroundHex = color,
                Alignment = alignment
            };
        }

        public TextRun ToRun(string text) => new()
        {
            Text = text,
            Bold = Bold,
            Italic = Italic,
            Underline = Underline,
            FontSize = FontSize,
            FontFamily = FontFamily,
            ForegroundHex = ForegroundHex
        };

        private static Dictionary<string, string> ParseStyle(string style)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(style))
            {
                return map;
            }

            foreach (var part in style.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var idx = part.IndexOf(':');
                if (idx <= 0)
                {
                    continue;
                }

                var key = part[..idx].Trim();
                var value = part[(idx + 1)..].Trim();
                if (key.Length > 0)
                {
                    map[key] = value;
                }
            }

            return map;
        }

        private static bool HasFontWeightBold(Dictionary<string, string> style)
        {
            if (!style.TryGetValue("font-weight", out var weight))
            {
                return false;
            }

            if (weight.Contains("bold", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return int.TryParse(weight, out var numeric) && numeric >= 600;
        }

        private static bool TryParseFontSize(string? value, out double size)
        {
            size = 12;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            value = value.Trim().ToLowerInvariant();
            if (value.EndsWith("pt") && double.TryParse(value[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out size))
            {
                return true;
            }

            if (value.EndsWith("px") && double.TryParse(value[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out var px))
            {
                size = px * 0.75;
                return true;
            }

            if (value.EndsWith("em") && double.TryParse(value[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out var em))
            {
                size = 12 * em;
                return true;
            }

            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out size);
        }

        private static bool TryParseColor(string value, out string hex)
        {
            hex = "#1A1A1A";
            value = value.Trim();

            if (value.StartsWith('#') && (value.Length is 4 or 7 or 9))
            {
                if (value.Length == 4)
                {
                    hex = $"#{value[1]}{value[1]}{value[2]}{value[2]}{value[3]}{value[3]}";
                }
                else
                {
                    hex = value[..7].ToUpperInvariant();
                }

                return true;
            }

            var rgb = Regex.Match(value, @"rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)", RegexOptions.IgnoreCase);
            if (rgb.Success)
            {
                hex = $"#{int.Parse(rgb.Groups[1].Value):X2}{int.Parse(rgb.Groups[2].Value):X2}{int.Parse(rgb.Groups[3].Value):X2}";
                return true;
            }

            return false;
        }

        private static string NormalizeAlignment(string value) =>
            value.Trim().ToLowerInvariant() switch
            {
                "center" or "middle" => "Center",
                "right" or "end" => "Right",
                "justify" => "Justify",
                _ => "Left"
            };
    }
}
