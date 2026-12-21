namespace Njord.Composition.Tests;

public sealed class KeyedServiceFactoryTests
{
    private static readonly Greeter _english = new("en");
    private static readonly Greeter _french = new("fr");

    [Fact]
    public void Gives_the_service_of_its_key()
    {
        var factory = new KeyedServiceFactory<string, IGreeter>([_english, _french]);

        Assert.True(factory.TryGet("fr", out var greeter));
        Assert.Same(_french, greeter);
        Assert.Equal(["en", "fr"], factory.Keys);
    }

    [Fact]
    public void Key_without_a_service_gives_nothing()
    {
        var factory = new KeyedServiceFactory<string, IGreeter>([_english]);

        Assert.False(factory.TryGet("de", out var greeter));
        Assert.Null(greeter);
    }

    [Fact]
    public void Two_services_with_the_same_key_are_refused()
    {
        var exception = Assert.Throws<ArgumentException>(() => new KeyedServiceFactory<string, IGreeter>([_english, new Greeter("en")]));

        Assert.Contains("en", exception.Message, StringComparison.Ordinal);
    }
}
