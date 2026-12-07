using Avalonia.Input.Platform;

namespace StyledTextToPdf.Services;

public static class ClipboardReader
{
    public static async Task<(string? Html, string? Plain)> ReadAsync(IClipboard? clipboard)
    {
        if (clipboard is null) return (null, null);

        string? html = null;
        foreach (var format in new[] { "text/html", "HTML Format", "text/html;charset=utf-8" })
        {
            try
            {
                var data = await clipboard.GetDataAsync(format);
                html = data switch
                {
                    string s when !string.IsNullOrWhiteSpace(s) => s,
                    byte[] bytes when bytes.Length > 0 => System.Text.Encoding.UTF8.GetString(bytes),
                    _ => null
                };
                if (!string.IsNullOrWhiteSpace(html)) break;
            }
            catch { }
        }

        string? plain = null;
        try { plain = await clipboard.GetTextAsync(); } catch { }
        return (html, plain);
    }
}