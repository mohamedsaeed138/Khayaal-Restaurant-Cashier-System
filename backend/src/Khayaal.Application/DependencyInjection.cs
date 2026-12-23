using FluentValidation;
using Khayaal.Application.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Khayaal.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) => services
        .AddValidatorsFromAssemblyContaining<OrderDraftValidator>()
        .AddScoped<MenuService>().AddScoped<MaterialService>().AddScoped<RecipeService>()
        .AddScoped<PurchaseService>().AddScoped<BillService>().AddScoped<BookingService>()
        .AddScoped<ReportService>().AddScoped<SettingsService>().AddScoped<AuditService>();
}
