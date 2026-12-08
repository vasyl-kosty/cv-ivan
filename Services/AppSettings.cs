namespace StyledTextToPdf.Services;

public static class AppSettings
{
    private static string SettingsFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CV-Ivan");

    private static string ParentFolderFile => Path.Combine(SettingsFolder, "parent-folder.txt");

    private static string FileNameFile => Path.Combine(SettingsFolder, "file-name.txt");

    public static string? LoadParentFolder() => ReadSetting(ParentFolderFile);

    public static void SaveParentFolder(string? path) => WriteSetting(ParentFolderFile, path);

    public static string? LoadFileName() => ReadSetting(FileNameFile);

    public static void SaveFileName(string? name) => WriteSetting(FileNameFile, name);

    private static string? ReadSetting(string file)
    {
        try
        {
            if (!File.Exists(file))
            {
                return null;
            }

            var value = File.ReadAllText(file).Trim();
            return string.IsNullOrWhiteSpace(value) ? null : value;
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

    private static void WriteSetting(string file, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        Directory.CreateDirectory(SettingsFolder);
        File.WriteAllText(file, value.Trim());
    }
}
