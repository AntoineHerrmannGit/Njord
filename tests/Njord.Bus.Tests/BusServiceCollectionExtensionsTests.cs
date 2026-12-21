using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus.Delivery;
using Njord.Bus.Sockets;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;
using Njord.Domain.Time;

namespace Njord.Bus.Tests;

public sealed class BusServiceCollectionExtensionsTests
{
    private static readonly string _socketPath = Path.Combine(Path.GetTempPath(), "njord-composition.sock");

    [Fact]
    public async Task Clients_of_the_process_reach_each_other_through_the_router_of_its_section()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IClock>(new ReplayClock(Timestamp.UnixEpoch));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        var catalogs = new BusCatalogSet([BusContractCatalog.Identity]);
        var section = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("SocketPath", _socketPath), new KeyValuePair<string, string?>("DeadAfter", "00:02:00")])
            .Build();

        services.AddSocketBusRouter(section, catalogs);

        await using var container = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        var router = container.GetRequiredService<SocketBusRouter>();
        Assert.Equal(_socketPath, router.SocketPath);
        var clients = container.GetRequiredService<IBusClientFactory>();
        await using var publisher = await clients.ConnectAsync(TestContext.Current.CancellationToken);
        await using var subscriber = await clients.ConnectAsync(TestContext.Current.CancellationToken);
        var prices = new Inbox<PriceChanged>();
        subscriber.Subscribe<PriceChanged>(new TopicPattern("md.quote.1842"), DeliveryMode.EveryMessage, (message, _, _) =>
        {
            prices.Add(message);
            return ValueTask.CompletedTask;
        });

        await publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(1), TestContext.Current.CancellationToken);

        Assert.Equal(new PriceChanged(1), await prices.NextAsync());
    }

    [Fact]
    public void Socket_path_left_out_is_the_default_path()
    {
        Assert.Equal(BusSocketPath.Default, new BusOptions().SocketPathOrDefault());
    }
}
