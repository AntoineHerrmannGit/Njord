using Njord.Architecture.Tests.Projects;

namespace Njord.Architecture.Tests.Tests;

public sealed class LayerClassifierTests
{
    [Theory]
    [InlineData("src/Core/Njord.Domain/Njord.Domain.csproj", Layer.Core, false)]
    [InlineData("src/Core/Njord.Contracts/Njord.Contracts.csproj", Layer.ApplicationContracts, false)]
    [InlineData("src/Modules/Njord.Data/Njord.Data.csproj", Layer.Business, false)]
    [InlineData("src/Infrastructure/Njord.Bus/Njord.Bus.csproj", Layer.Technical, false)]
    [InlineData("src/Ui/Njord.Ui.Core/Njord.Ui.Core.csproj", Layer.Presentation, false)]
    [InlineData("src/Hosts/Njord.Live/Njord.Live.csproj", Layer.Host, false)]
    [InlineData("src/Build/Njord.Contracts.Generators/Njord.Contracts.Generators.csproj", Layer.BuildTool, false)]
    [InlineData("src/Plugins/Njord.Plugin.Charting/Njord.Plugin.Charting.csproj", Layer.Presentation, true)]
    [InlineData(@"src\Plugins\Njord.Connector.Vendor\Njord.Connector.Vendor.csproj", Layer.Technical, true)]
    public void Project_layer_is_derived_from_its_folder(string path, Layer expectedLayer, bool expectedDynamic)
    {
        // When
        var (layer, isLoadedDynamically) = LayerClassifier.Classify(path);

        // Then
        Assert.Equal(expectedLayer, layer);
        Assert.Equal(expectedDynamic, isLoadedDynamically);
    }

    [Fact]
    public void Project_in_an_unmapped_folder_is_rejected()
    {
        // When / Then
        Assert.Throws<InvalidOperationException>(() => LayerClassifier.Classify("src/Misc/Njord.Misc/Njord.Misc.csproj"));
    }
}
