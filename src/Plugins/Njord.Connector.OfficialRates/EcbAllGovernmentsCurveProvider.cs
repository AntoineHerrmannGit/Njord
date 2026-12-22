namespace Njord.Connector.OfficialRates;

/// <summary>The ECB curve of every government of the euro area, <c>EUR.ALL.ECB</c>.</summary>
internal sealed class EcbAllGovernmentsCurveProvider : EcbCurveProvider
{
    public EcbAllGovernmentsCurveProvider(CurveDownload download)
        : base(download, "ALL", "G_N_C")
    {
    }
}
