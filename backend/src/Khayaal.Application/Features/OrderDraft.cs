using FluentValidation;

namespace Khayaal.Application;

public sealed record OrderLine(int MenuItemId, int Quantity);

/// <summary>What the till wants to sell. Prices are never sent; the key makes saving it twice harmless.</summary>
public sealed record OrderDraft(Guid IdempotencyKey, IReadOnlyList<OrderLine> Lines)
{
    public Dictionary<int, int> Merged() => Lines.GroupBy(l => l.MenuItemId).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
}

public sealed class OrderDraftValidator : AbstractValidator<OrderDraft>
{
    public OrderDraftValidator()
    {
        RuleFor(x => x.IdempotencyKey).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty().Must(l => l is null || l.Count <= 200);
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(x => x.MenuItemId).GreaterThan(0);
            l.RuleFor(x => x.Quantity).InclusiveBetween(1, 1000);
        });
    }
}
