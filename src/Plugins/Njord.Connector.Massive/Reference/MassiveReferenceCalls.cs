using System.Text.Json;
using Njord.Connector.Massive.Datasets;
using Njord.Data.Sources;
using Njord.Domain.MarketData;
using Njord.Reference;

namespace Njord.Connector.Massive.Reference;

/// <summary>The calls of one import to the reference endpoints of Massive, with the API key read once.</summary>
internal sealed class MassiveReferenceCalls
{
    private readonly MassiveConnection _connection;
    private readonly string _apiKey;

    public MassiveReferenceCalls(MassiveConnection connection, string apiKey)
    {
        _connection = connection;
        _apiKey = apiKey;
    }

    /// <summary>The source, whose name is the scheme of the codes of Massive.</summary>
    public DataSource Source
        => _connection.Options.Source;

    /// <summary>The code of the index the options of <paramref name="root"/> are written on, such as <c>SPX</c> for <c>SPXW</c>.</summary>
    public string IndexOfOptionRoot(string root)
        => _connection.Options.IndexOfOptionRoot(root);

    /// <summary>Calls <paramref name="relative"/> and reads its answer.</summary>
    public Task<MassiveAnswer<T>> GetAsync<T>(string relative, Func<JsonElement, T> read, CancellationToken cancellationToken)
        => _connection.GetAsync(_connection.Address(relative), _apiKey, read, cancellationToken);

    /// <summary>Calls <paramref name="relative"/>, then every next page, and reads each item of their results.</summary>
    public async Task<MassiveAnswer<List<T>>> GetAllPagesAsync<T>(string relative, Func<JsonElement, T> readItem, CancellationToken cancellationToken)
    {
        var items = new List<T>();
        Uri? page = _connection.Address(relative);
        while (page is not null)
        {
            var answer = await _connection.GetAsync(page, _apiKey, document => ReadPage(document, readItem), cancellationToken).ConfigureAwait(false);
            if (answer.Failure is not null)
            {
                return MassiveAnswer<List<T>>.Failed(answer.Failure);
            }

            items.AddRange(answer.Value!.Items);
            page = answer.Value.NextPage;
        }

        return MassiveAnswer<List<T>>.Read(items);
    }

    /// <summary>The failure of a call, as a failure of the import.</summary>
    public static ReferenceLookup Failed(ProviderFailure failure)
    {
        switch (failure.Reason)
        {
            case ProviderFailureReason.Unauthorized:
                return ReferenceLookup.Failed(ReferenceFailureReason.Unauthorized, failure.Message);
            case ProviderFailureReason.NotCovered:
                return ReferenceLookup.Failed(ReferenceFailureReason.NotCovered, failure.Message);
            default:
                return ReferenceLookup.Failed(ReferenceFailureReason.Unavailable, failure.Message);
        }
    }

    private static (List<T> Items, Uri? NextPage) ReadPage<T>(JsonElement document, Func<JsonElement, T> readItem)
        => (MassiveJson.Results(document).Select(readItem).ToList(), MassiveJson.NextPage(document));
}
