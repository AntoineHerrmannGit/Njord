using Microsoft.Extensions.Hosting;

namespace Njord.Host;

/// <summary>Tells the user of a command, which has no log, that no provider can serve it, and which plugins were left out.</summary>
internal static class LeftOutPluginWriter
{
    /// <summary>Writes <paramref name="rejection"/>, then each plugin <paramref name="host"/> left out, with the reason.</summary>
    public static async Task WriteAsync(string rejection, IHost host, TextWriter output)
    {
        await output.WriteLineAsync(rejection).ConfigureAwait(false);
        foreach (var failure in HostComposition.PluginFailuresOf(host))
        {
            await output.WriteLineAsync($"Plugin left out: {failure.Folder}: {failure.Reason}").ConfigureAwait(false);
        }
    }
}
