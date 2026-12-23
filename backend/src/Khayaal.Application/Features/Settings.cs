using FluentValidation;
using Khayaal.Domain;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Application.Features;

public sealed record SettingsDto(Currency Currency, IReadOnlyList<Currency> Currencies);
public sealed record UpdateSettings(string CurrencyCode);

public sealed class UpdateSettingsValidator : AbstractValidator<UpdateSettings>
{
    public UpdateSettingsValidator() => RuleFor(x => x.CurrencyCode).Must(c => Currency.Find(c ?? "") is not null).WithErrorCode("UnknownCurrency");
}

public sealed class SettingsService(IAppDb db)
{
    public async Task<Currency> CurrencyAsync(CancellationToken ct) =>
        Currency.Find(await db.Settings.Select(s => s.CurrencyCode).FirstAsync(ct))!;

    public async Task<SettingsDto> GetAsync(CancellationToken ct) => new(await CurrencyAsync(ct), Currency.All);

    public async Task<Result> UpdateAsync(UpdateSettings r, CancellationToken ct)
    {
        (await db.Settings.FirstAsync(ct)).CurrencyCode = r.CurrencyCode;
        return await db.SaveAsync(ct: ct);
    }
}
