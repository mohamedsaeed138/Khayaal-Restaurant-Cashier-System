namespace Khayaal.Domain;

/// <summary>The last number given out for one kind of document.</summary>
public sealed class NumberCounter
{
    public const string Bill = "Bill";

    public required string Key { get; set; }
    public int LastValue { get; set; }
}
