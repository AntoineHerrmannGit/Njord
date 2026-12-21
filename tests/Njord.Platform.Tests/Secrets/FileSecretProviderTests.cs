using Njord.Platform.Secrets;

namespace Njord.Platform.Tests.Secrets;

public sealed class FileSecretProviderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-secrets-").FullName;

    public void Dispose()
        => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Secret_written_in_the_file_is_found()
    {
        var path = await WriteAsync("""{ "massive.api_key": "abc", "other": "x" }""");

        var secret = await new FileSecretProvider(path).FindSecretAsync("massive.api_key", TestContext.Current.CancellationToken);

        Assert.Equal("abc", secret);
    }

    [Fact]
    public async Task Secret_changed_in_the_file_is_taken_at_once()
    {
        var path = await WriteAsync("""{ "massive.api_key": "old" }""");
        var secrets = new FileSecretProvider(path);
        await secrets.FindSecretAsync("massive.api_key", TestContext.Current.CancellationToken);

        await File.WriteAllTextAsync(path, """{ "massive.api_key": "new" }""", TestContext.Current.CancellationToken);

        Assert.Equal("new", await secrets.FindSecretAsync("massive.api_key", TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("""{ "other": "x" }""")]
    [InlineData("""{ "massive.api_key": "  " }""")]
    public async Task Absent_or_blank_secret_is_none(string content)
    {
        var path = await WriteAsync(content);

        Assert.Null(await new FileSecretProvider(path).FindSecretAsync("massive.api_key", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Missing_file_means_no_secret()
    {
        var secrets = new FileSecretProvider(Path.Combine(_folder, "missing.json"));

        Assert.Null(await secrets.FindSecretAsync("massive.api_key", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Malformed_file_is_reported()
    {
        var path = await WriteAsync("""{ "massive.api_key": 12 }""");

        await Assert.ThrowsAsync<InvalidDataException>(
            () => new FileSecretProvider(path).FindSecretAsync("massive.api_key", TestContext.Current.CancellationToken));
    }

    private async Task<string> WriteAsync(string content)
    {
        var path = Path.Combine(_folder, "secrets.json");
        await File.WriteAllTextAsync(path, content, TestContext.Current.CancellationToken);
        return path;
    }
}
