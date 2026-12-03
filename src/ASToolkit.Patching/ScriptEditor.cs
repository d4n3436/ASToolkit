using ASToolkit.Formats;

namespace ASToolkit.Patching;

/// <summary>
/// Provides methods for applying and undoing text replacements in a game folder's script files.
/// </summary>
public static class ScriptEditor
{
    /// <summary>
    /// Represents the extension of the copy of a file before it was edited.
    /// </summary>
    public const string BackupExtension = ".orig";

    /// <summary>
    /// Applies a text replacement to a file and saves a copy of the original file.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="edit">The replacement to apply.</param>
    /// <returns><see langword="true"/> if the file was changed; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="InvalidDataException">The file doesn't contain the replaced text as many times as expected by the edit.</exception>
    public static bool Apply(string gameFolder, ScriptEdit edit) => Replace(gameFolder, edit, undo: false);

    /// <summary>
    /// Undoes a text replacement in a file and deletes the copy of the original file when it matches the result.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="edit">The replacement to undo.</param>
    /// <returns><see langword="true"/> if the file was changed; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="InvalidDataException">The file doesn't contain the replacement as many times as expected by the edit.</exception>
    public static bool UndoEdit(string gameFolder, ScriptEdit edit) => Replace(gameFolder, edit, undo: true);

    private static bool Replace(string gameFolder, ScriptEdit edit, bool undo)
    {
        string path = Path.Combine(gameFolder, edit.File);
        if (!File.Exists(path))
        {
            return false;
        }

        string text = GameTextEncoding.Cyrillic.GetString(File.ReadAllBytes(path));
        string newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string old = edit.Old.Replace("\n", newline, StringComparison.Ordinal);
        string replacement = edit.New.Replace("\n", newline, StringComparison.Ordinal);
        (string from, string to) = undo ? (replacement, old) : (old, replacement);
        if (!undo && text.Contains(replacement, StringComparison.Ordinal))
        {
            return false;
        }

        int found = text.AsSpan().Count(from);
        if (found == 0 && undo)
        {
            return false;
        }

        if (found != edit.Count)
        {
            throw new InvalidDataException($"The edit in {edit.File} expects {edit.Count} occurrences of '{from.Split('\n')[0].Trim()}', but the file has {found}.");
        }

        byte[] edited = GameTextEncoding.Cyrillic.GetBytes(text.Replace(from, to, StringComparison.Ordinal));
        string backup = path + BackupExtension;
        if (!undo && !File.Exists(backup))
        {
            File.Copy(path, backup);
        }

        File.WriteAllBytes(path, edited);
        if (undo && File.Exists(backup) && File.ReadAllBytes(backup).AsSpan().SequenceEqual(edited))
        {
            File.Delete(backup);
        }

        return true;
    }
}
