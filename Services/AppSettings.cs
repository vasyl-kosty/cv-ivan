namespace StyledTextToPdf.Services;

public static class AppSettings
{
    private static string SettingsFile =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "CV-Ivan",
            "parent-folder.txt");

    public static string? LoadParentFolder()
    {
        try
        {
            if (!File.Exists(SettingsFile))
            {
                return null;
            }

            var path = File.ReadAllText(SettingsFile).Trim();
            return string.IsNullOrWhiteSpace(path) ? null : path;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static void SaveParentFolder(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var file = SettingsFile;
        var folder = Path.GetDirectoryName(file);
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        Directory.CreateDirectory(folder);
        File.WriteAllText(file, path.Trim());
    }
}
