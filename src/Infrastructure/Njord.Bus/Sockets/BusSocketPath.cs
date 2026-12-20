using System.Text;

namespace Njord.Bus.Sockets;

/// <summary>
/// The address of the router: the path of its Unix socket, a special empty file through which the processes connect.
/// By default in the local data folder of the application, configurable.
/// </summary>
public static class BusSocketPath
{
    /// <summary>
    /// Longest path accepted, in UTF-8 bytes: the operating systems keep socket paths in 108 bytes, terminator
    /// included.
    /// </summary>
    public const int MaximumLength = 107;

    /// <summary>
    /// The default path: <c>%LOCALAPPDATA%\Njord\bus.sock</c> on Windows, <c>~/.local/share/Njord/bus.sock</c> on Linux.
    /// </summary>
    public static string Default
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Njord", "bus.sock");

    /// <summary>Checks that <paramref name="path"/> can address a Unix socket.</summary>
    /// <exception cref="ArgumentException">The path is empty, relative or too long.</exception>
    public static void Validate(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException($"The bus socket path '{path}' must be absolute.", nameof(path));
        }

        var length = Encoding.UTF8.GetByteCount(path);
        if (length > MaximumLength)
        {
            throw new ArgumentException(
                $"The bus socket path '{path}' is {length} bytes long; the system accepts at most {MaximumLength}. Configure a shorter path.",
                nameof(path));
        }
    }
}
