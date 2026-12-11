using System.IO;

namespace SQLBI.Whiteboard;

/// <summary>
/// Moves settings and session data from the SQLBI Whiteboard layout to Ostraboard once.
/// </summary>
internal static class AppDataMigration
{
    public static void MigrateIfNeeded()
    {
        MigrateRoamingChannel(AppChannel.Name);
        MigrateMermaidProfile();
    }

    private static void MigrateRoamingChannel(string? channelName)
    {
        var oldFolderName = channelName is null ? "Whiteboard" : $"Whiteboard {channelName}";
        var newFolderName = AppChannel.SettingsFolderName;

        var applicationData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var legacyPath = Path.Combine(applicationData, "SQLBI", oldFolderName);
        var targetPath = Path.Combine(applicationData, newFolderName);

        TryMoveDirectory(legacyPath, targetPath);
    }

    private static void MigrateMermaidProfile()
    {
        var localApplicationData =
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var legacyPath = Path.Combine(localApplicationData, "SQLBI", "Whiteboard", "Mermaid");
        var targetPath = Path.Combine(localApplicationData, "Ostraboard", "Mermaid");

        TryMoveDirectory(legacyPath, targetPath);
    }

    private static void TryMoveDirectory(string legacyPath, string targetPath)
    {
        if (!Directory.Exists(legacyPath) || Directory.Exists(targetPath))
        {
            return;
        }

        var parent = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        try
        {
            Directory.Move(legacyPath, targetPath);
        }
        catch (IOException)
        {
            CopyDirectory(legacyPath, targetPath);
        }
        catch (UnauthorizedAccessException)
        {
            CopyDirectory(legacyPath, targetPath);
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            var targetFile = Path.Combine(destination, relative);
            var targetDirectory = Path.GetDirectoryName(targetFile);
            if (!string.IsNullOrEmpty(targetDirectory))
            {
                Directory.CreateDirectory(targetDirectory);
            }

            File.Copy(file, targetFile, overwrite: true);
        }
    }
}