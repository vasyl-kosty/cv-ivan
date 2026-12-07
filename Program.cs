using Avalonia;
using StyledTextToPdf.Services;

namespace StyledTextToPdf;

sealed class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Any(a => string.Equals(a, "--generate-sample", StringComparison.OrdinalIgnoreCase)))
            return GenerateSamplePdf(args);

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    private static int GenerateSamplePdf(string[] args)
    {
        var outputIndex = Array.FindIndex(args, a => string.Equals(a, "--output", StringComparison.OrdinalIgnoreCase));
        var outputFolder = outputIndex >= 0 && outputIndex + 1 < args.Length
            ? args[outputIndex + 1]
            : Path.Combine(Directory.GetCurrentDirectory(), "sample-output");

        var document = ClipboardHtmlParser.Parse("""
            <html><body><!--StartFragment-->
            <h1 style="color:#0F3D68">Quarterly Summary</h1>
            <p>This paragraph has <b>bold</b>, <i>italic</i>, and <u>underlined</u> text.</p>
            <p style="text-align:center">Centered line with <span style="color:#B23A48; font-size:16pt">accent color</span>.</p>
            <p>Paste from Word or a browser and the app keeps the styles in the PDF.</p>
            <!--EndFragment--></body></html>
            """);

        Console.WriteLine(StyledPdfExporter.Export(document, outputFolder, "sample-styled-text.pdf"));
        return 0;
    }
}