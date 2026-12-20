namespace Njord.Serialization.Generators.Tests;

public sealed class BusMessageGeneratorTests
{
    #region Generated code

    [Fact]
    public void Valid_messages_compile_with_their_catalog()
    {
        // Given
        const string source = """
            using Njord.Serialization;
            namespace Samples;
            public readonly record struct Level(long Price, long Quantity);
            [BusMessage(1)] public sealed partial record Book(string Venue, IReadOnlyList<Level> Bids, Level[]? Asks);
            [BusMessage(2)] public readonly partial record struct Tick(long Sequence, Level Best);
            """;

        // When
        var run = GeneratorRun.Of("using System.Collections.Generic;\n" + source);

        // Then
        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Empty(run.CompilationErrors);
        Assert.Contains("Samples.Book.BusMessage.g.cs", run.GeneratedFiles);
        Assert.Contains("BusContractCatalog.g.cs", run.GeneratedFiles);
    }

    [Fact]
    public void Converter_serializes_a_type_that_cannot_be_decomposed()
    {
        // Given
        const string source = """
            using Njord.Serialization;
            [assembly: BusConverter(typeof(Samples.CodeConverter))]
            namespace Samples;
            public sealed class Code(string text) { public override string ToString() => text; }
            public sealed class CodeConverter : IBusConverter<Code>
            {
                public static int GetSerializedSize(Code value) => BusSize.OfString(value.ToString());
                public static void Write(ref BusWriter writer, Code value) => writer.WriteString(value.ToString());
                public static Code Read(ref BusReader reader) => new(reader.ReadString());
            }
            [BusMessage(1)] public sealed partial record Order(Code Code);
            """;

        // When
        var run = GeneratorRun.Of(source);

        // Then
        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Empty(run.CompilationErrors);
    }

    #endregion

    #region Contract errors

    [Fact]
    public void Message_that_is_not_partial_is_rejected()
    {
        // When
        var run = GeneratorRun.Of("[Njord.Serialization.BusMessage(1)] public sealed record Order(int Id);");

        // Then
        Assert.Equal(["NJS001"], run.GeneratorDiagnosticIds);
    }

    [Fact]
    public void Type_without_a_matching_constructor_and_without_converter_is_rejected()
    {
        // Given a member whose constructor parameter matches no property
        const string source = """
            public sealed class Code(string text) { public override string ToString() => text; }
            [Njord.Serialization.BusMessage(1)] public sealed partial record Order(Code Code);
            """;

        // When
        var run = GeneratorRun.Of(source);

        // Then
        var error = Assert.Single(run.GeneratorDiagnostics);
        Assert.Equal("NJS002", error.Id);
        Assert.Contains("Order.Code", error.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void Type_that_contains_itself_is_rejected()
    {
        // Given
        const string source = """
            public sealed record Node(int Value, Node? Next);
            [Njord.Serialization.BusMessage(1)] public sealed partial record Chain(Node Head);
            """;

        // When
        var run = GeneratorRun.Of(source);

        // Then
        Assert.Equal(["NJS002"], run.GeneratorDiagnosticIds);
    }

    [Fact]
    public void Type_identifier_zero_is_rejected()
    {
        // When
        var run = GeneratorRun.Of("[Njord.Serialization.BusMessage(0)] public sealed partial record Order(int Id);");

        // Then
        Assert.Equal(["NJS003"], run.GeneratorDiagnosticIds);
    }

    [Fact]
    public void Type_identifier_used_twice_is_rejected()
    {
        // Given
        const string source = """
            [Njord.Serialization.BusMessage(7)] public sealed partial record First(int Id);
            [Njord.Serialization.BusMessage(7)] public sealed partial record Second(int Id);
            """;

        // When
        var run = GeneratorRun.Of(source);

        // Then
        Assert.Equal(["NJS004"], run.GeneratorDiagnosticIds);
    }

    [Fact]
    public void Converter_that_implements_no_converter_interface_is_rejected()
    {
        // Given
        const string source = """
            [assembly: Njord.Serialization.BusConverter(typeof(NotAConverter))]
            public sealed class NotAConverter;
            """;

        // When
        var run = GeneratorRun.Of(source);

        // Then
        Assert.Equal(["NJS005"], run.GeneratorDiagnosticIds);
    }

    #endregion
}
