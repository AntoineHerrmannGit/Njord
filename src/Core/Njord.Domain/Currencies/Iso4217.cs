using Njord.Domain.Instruments;

namespace Njord.Domain.Currencies;

/// <summary>
/// The ISO 4217 currencies most used in trading, with their decimal places, and the sub-units used to quote prices:
/// pence (<c>GBX</c>), South African cents (<c>ZAC</c>) and Israeli agorot (<c>ILA</c>), worth a hundredth of their
/// currency. A sub-unit has no decimal place: a hundredth of a pound is a penny.
/// </summary>
internal static class Iso4217
{
    /// <summary>The definitions, main currencies first.</summary>
    public static IReadOnlyList<CurrencyDefinition> Definitions { get; } =
    [
        Main("USD", "US dollar", 2),
        Main("EUR", "Euro", 2),
        Main("JPY", "Japanese yen", 0),
        Main("GBP", "Pound sterling", 2),
        Main("CHF", "Swiss franc", 2),
        Main("CAD", "Canadian dollar", 2),
        Main("AUD", "Australian dollar", 2),
        Main("NZD", "New Zealand dollar", 2),
        Main("SEK", "Swedish krona", 2),
        Main("NOK", "Norwegian krone", 2),
        Main("DKK", "Danish krone", 2),
        Main("ISK", "Icelandic krona", 0),
        Main("PLN", "Polish zloty", 2),
        Main("CZK", "Czech koruna", 2),
        Main("HUF", "Hungarian forint", 2),
        Main("RON", "Romanian leu", 2),
        Main("TRY", "Turkish lira", 2),
        Main("ILS", "Israeli new shekel", 2),
        Main("ZAR", "South African rand", 2),
        Main("HKD", "Hong Kong dollar", 2),
        Main("SGD", "Singapore dollar", 2),
        Main("CNY", "Chinese yuan renminbi", 2),
        Main("KRW", "South Korean won", 0),
        Main("TWD", "New Taiwan dollar", 2),
        Main("INR", "Indian rupee", 2),
        Main("IDR", "Indonesian rupiah", 2),
        Main("MYR", "Malaysian ringgit", 2),
        Main("PHP", "Philippine peso", 2),
        Main("THB", "Thai baht", 2),
        Main("VND", "Vietnamese dong", 0),
        Main("SAR", "Saudi riyal", 2),
        Main("AED", "UAE dirham", 2),
        Main("QAR", "Qatari riyal", 2),
        Main("KWD", "Kuwaiti dinar", 3),
        Main("BHD", "Bahraini dinar", 3),
        Main("OMR", "Omani rial", 3),
        Main("JOD", "Jordanian dinar", 3),
        Main("EGP", "Egyptian pound", 2),
        Main("BRL", "Brazilian real", 2),
        Main("MXN", "Mexican peso", 2),
        Main("CLP", "Chilean peso", 0),
        Main("COP", "Colombian peso", 2),
        Main("PEN", "Peruvian sol", 2),
        Main("ARS", "Argentine peso", 2),
        Hundredth("GBX", "Pound sterling pence", "GBP"),
        Hundredth("ZAC", "South African rand cents", "ZAR"),
        Hundredth("ILA", "Israeli agorot", "ILS"),
    ];

    private static CurrencyDefinition Main(string code, string name, int decimals)
        => new(new Currency(code), name, decimals);

    private static CurrencyDefinition Hundredth(string code, string name, string mainCode)
        => new(new Currency(code), name, 0, new Currency(mainCode), 0.01m);
}
