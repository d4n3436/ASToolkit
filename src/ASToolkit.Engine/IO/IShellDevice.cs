namespace ASToolkit.Engine.IO;

/// <summary>
/// Defines the shell that opens files, programs and links.
/// </summary>
public interface IShellDevice
{
    /// <summary>
    /// Opens a file, program or link in a visible window.
    /// </summary>
    /// <param name="file">The file, program or link to open.</param>
    /// <param name="parameters">The command line passed to a program, or an empty string for none.</param>
    void Execute(string file, string parameters);
}
