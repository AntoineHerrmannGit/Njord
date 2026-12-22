namespace Njord.Connector.OfficialRates;

/// <summary>The ECB curve of the governments of the euro area rated AAA, <c>EUR.AAA.ECB</c>.</summary>
internal sealed class EcbBestRatedCurveProvider : EcbCurveProvider
{
    public EcbBestRatedCurveProvider(CurveDownload download)
        : base(download, "AAA", "G_N_A")
    {
    }
}
