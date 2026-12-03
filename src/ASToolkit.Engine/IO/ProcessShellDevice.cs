using System.ComponentModel;
using System.Diagnostics;

namespace ASToolkit.Engine.IO;

/// <summary>
/// Represents the operating system's shell that opens files, programs and links.
/// </summary>
public sealed class ProcessShellDevice : IShellDevice
{
    /// <inheritdoc/>
    public void Execute(string file, string parameters)
    {
        if (file.Length == 0)
            return;

        try
        {
            using var process = Process.Start(new ProcessStartInfo(file, parameters) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
        }
    }
}
