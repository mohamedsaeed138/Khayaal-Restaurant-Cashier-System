using Khayaal.Application;
using Khayaal.Application.Features;
using Khayaal.Infrastructure.Identity;
using Khayaal.Infrastructure.Persistence;
using Khayaal.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Khayaal.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString, string logFolder)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<SlowQueryInterceptor>();
        services.AddDbContext<AppDbContext>((sp, o) => o.UseSqlServer(connectionString, s => s.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
            .AddInterceptors(sp.GetRequiredService<SlowQueryInterceptor>()));
        services.AddScoped<IAppDb>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddHttpContextAccessor();
        services.AddScoped<HttpCurrentUser>().AddScoped<ICurrentUser>(sp => sp.GetRequiredService<HttpCurrentUser>());

        services.AddIdentityCore<ApplicationUser>(o =>
            {
                // Length matters more than forced symbols, which mostly lead to predictable passwords.
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = o.Password.RequireLowercase = o.Password.RequireUppercase = o.Password.RequireNonAlphanumeric = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
            })
            .AddEntityFrameworkStores<AppDbContext>().AddSignInManager().AddClaimsPrincipalFactory<ClaimsFactory>();

        services.AddScoped<SecurityAudit>().AddScoped<CredentialChecker>().AddScoped<Seeder>();
        services.AddScoped<IAuthService, AuthService>().AddScoped<IUserService, UserService>().AddScoped<IApprovals, ApprovalService>();
        services.AddSingleton<IImageProcessor, ImageProcessor>().AddSingleton<IExcelExporter, ExcelExporter>();
        services.AddSingleton(new LogFolder(logFolder)).AddSingleton<ILogReader, LogReader>();
        return services;
    }
}
