using Khayaal.Application;
using Khayaal.Application.Features;
using Khayaal.Infrastructure.Identity;
using Khayaal.Infrastructure.Mail;
using Khayaal.Infrastructure.Persistence;
using Khayaal.Infrastructure.Services;
using Khayaal.Infrastructure.Storage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Khayaal.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString, string logFolder, string storageFolder, IConfigurationSection mail, bool development)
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
            .AddDefaultTokenProviders()
            .AddEntityFrameworkStores<AppDbContext>().AddSignInManager().AddClaimsPrincipalFactory<ClaimsFactory>();

        services.AddScoped<SecurityAudit>().AddScoped<CredentialChecker>().AddScoped<Seeder>();
        services.AddScoped<IAuthService, AuthService>().AddScoped<IUserService, UserService>().AddScoped<IApprovals, ApprovalService>();
        // Links from emails.
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(2));
        services.Configure<MailOptions>(mail);
        if (development && !mail.Get<MailOptions>()!.HasServer) services.AddSingleton<IEmailSender, FileEmailSender>();
        else services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<EmailQueue>().AddHostedService(sp => sp.GetRequiredService<EmailQueue>()).AddSingleton<ResetEmailLimit>();
        services.AddScoped<IAccountEmailService, AccountEmailService>();

        services.AddSingleton<IImageProcessor, ImageProcessor>().AddSingleton<IExcelExporter, ExcelExporter>();
        var storage = new StorageRoot(storageFolder);
        // These keys sign sessions and email links. Kept in the storage folder, a restart or a new version breaks neither.
        var keys = services.AddDataProtection().SetApplicationName("Khayaal").PersistKeysToFileSystem(new DirectoryInfo(storage.Keys));
        // On Windows a copy of the folder is useless on another computer.
        if (OperatingSystem.IsWindows()) keys.ProtectKeysWithDpapi(protectToLocalMachine: true);
        services.AddSingleton(storage).AddSingleton<IMenuPhotoStorage, MenuPhotoStorage>();
        services.AddSingleton<UnusedPhotoCleanup>().AddHostedService(sp => sp.GetRequiredService<UnusedPhotoCleanup>());
        services.AddSingleton(new LogFolder(logFolder)).AddSingleton<ILogReader, LogReader>();
        return services;
    }
}
