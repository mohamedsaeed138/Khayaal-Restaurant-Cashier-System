namespace Khayaal.Domain;

public sealed class RestaurantSettings : Entity
{
    public required string CurrencyCode { get; set; }
}

public sealed record Currency(string Code, string Symbol, string SymbolAr, int Decimals)
{
    public static readonly IReadOnlyList<Currency> All =
    [
        new("EGP", "EGP", "ج.م", 2), new("SAR", "SAR", "ر.س", 2), new("AED", "AED", "د.إ", 2),
        new("KWD", "KWD", "د.ك", 3), new("QAR", "QAR", "ر.ق", 2), new("BHD", "BHD", "د.ب", 3),
        new("OMR", "OMR", "ر.ع", 3), new("JOD", "JOD", "د.أ", 3), new("USD", "$", "$", 2),
        new("EUR", "€", "€", 2), new("GBP", "£", "£", 2),
    ];

    public static Currency? Find(string code) => All.FirstOrDefault(c => c.Code == code);
    public decimal Round(decimal amount) => Math.Round(amount, Decimals, MidpointRounding.AwayFromZero);
}
