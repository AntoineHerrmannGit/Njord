using Njord.Bus.Sockets;

namespace Njord.Bus.Tests.Sockets;

public sealed class BusSocketPathTests
{
    [Fact]
    public void Default_path_is_in_the_local_data_folder_of_the_application()
    {
        // When
        var path = BusSocketPath.Default;

        // Then
        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Assert.Equal(Path.Combine(localData, "Njord", "bus.sock"), path);
    }

    [Fact]
    public void Relative_path_is_rejected()
        => Assert.Throws<ArgumentException>(() => BusSocketPath.Validate(Path.Combine("Njord", "bus.sock")));

    [Fact]
    public void Path_longer_than_the_system_accepts_is_rejected()
    {
        // Given a path of 108 bytes
        var path = Path.Combine(Path.GetTempPath(), new string('n', 108));

        // When / Then the message says how to fix it
        var exception = Assert.Throws<ArgumentException>(() => BusSocketPath.Validate(path));
        Assert.Contains("shorter path", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Absolute_short_path_is_accepted()
        => BusSocketPath.Validate(Path.Combine(Path.GetTempPath(), "bus.sock"));
}
