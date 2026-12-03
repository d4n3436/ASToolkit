namespace ASToolkit.Patching;

/// <summary>
/// Provides methods for installing the widescreen mod.
/// </summary>
public static partial class WidescreenInstaller
{
    private const string ExecutableName = "AlienShooter.exe";
    private const string StatebarPath = "Maps/common_statebar.lgc";

    /// <summary>
    /// Applies the mod to a game folder and saves the original executable as an .orig file.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    public static void InstallMod(string gameFolder)
    {
        string executable = Path.Combine(gameFolder, ExecutableName);
        string backup = $"{executable}{ScriptEditor.BackupExtension}";
        byte[] patched = File.ReadAllBytes(File.Exists(backup) ? backup : executable);
        PatchExecutable(patched);
        if (!File.Exists(backup))
        {
            File.Copy(executable, backup);
        }

        File.WriteAllBytes(executable, patched);
        RestoreBackup(Path.Combine(gameFolder, StatebarPath));
        foreach (var edit in Edits)
        {
            ScriptEditor.Apply(gameFolder, edit);
        }
    }

    /// <summary>
    /// Takes the mod out of a game folder and returns the files it put back.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <returns>The paths of the files that were put back.</returns>
    public static string[] Remove(string gameFolder)
    {
        var restored = new List<string>();
        if (RestoreBackup(Path.Combine(gameFolder, StatebarPath)))
        {
            restored.Add(StatebarPath);
        }

        foreach (var edit in Edits.Reverse())
        {
            if (ScriptEditor.UndoEdit(gameFolder, edit) && !restored.Contains(edit.File))
            {
                restored.Add(edit.File);
            }
        }

        string executable = Path.Combine(gameFolder, ExecutableName);
        string backup = $"{executable}{ScriptEditor.BackupExtension}";
        if (File.Exists(backup))
        {
            File.Copy(backup, executable, overwrite: true);
            File.Delete(backup);
            restored.Add(ExecutableName);
        }

        return restored.ToArray();
    }

    private static bool RestoreBackup(string path)
    {
        if (!File.Exists(path + ScriptEditor.BackupExtension))
        {
            return false;
        }

        File.Move(path + ScriptEditor.BackupExtension, path, overwrite: true);
        return true;
    }
}
