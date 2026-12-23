namespace Khayaal.Application;

public static class Text
{
    /// <summary>Trims and collapses inner spaces, so "Lemon  Juice " and "Lemon Juice" are the same name.</summary>
    public static string Clean(string value) => string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    public static string? CleanOrNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
