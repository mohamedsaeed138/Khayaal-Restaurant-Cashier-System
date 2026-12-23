using Khayaal.Infrastructure.Identity;
using Khayaal.Infrastructure.Mail;
using Khayaal.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MimeKit;
using Xunit;

namespace Khayaal.Tests;

public class AccountEmailTests(AppFixture app) : IClassFixture<AppFixture>
{
    private const string First = "First-pass-1", Second = "Second-pass-2";

    private async Task<(int Id, string Name, Api Api)> Person()
    {
        var owner = await app.SignIn("owner");
        var name = AppFixture.Unique("mail").Replace(' ', '.');
        var id = (await owner.Post("users", new { userName = name, fullName = "Mai <b>Person</b>", role = "Cashier", password = "Temporary-1" })).Id;
        var api = await app.SignIn(name, "Temporary-1");
        Assert.Equal("auth.password_first", (await api.Put("auth/email", new { newEmail = "a@b.test", currentPassword = "Temporary-1" })).Code);
        Assert.Equal(200, (await api.Post("auth/change-password", new { currentPassword = "Temporary-1", newPassword = First })).Status);
        return (id, name, api);
    }

    private async Task<(int Id, string Name, Api Api, string Email)> PersonWithEmail()
    {
        var (id, name, api) = await Person();
        var email = name + "@khayaal.test";
        Assert.Equal(200, (await api.Put("auth/email", new { newEmail = email, currentPassword = First })).Status);
        Assert.Equal(204, (await api.Post("auth/confirm-email", Parts(await Received(email, "Confirm")))).Status);
        return (id, name, api, email);
    }

    private List<MimeMessage> Inbox(string to) =>
        [.. Directory.GetFiles(Directory.CreateDirectory(Path.Combine(app.StorageFolder, "emails")).FullName, "*.eml").Order().Select(f => MimeMessage.Load(f)).Where(m => m.To.Mailboxes.Any(b => b.Address == to))];

    private async Task<MimeMessage> Received(string to, string subject, int count = 1)
    {
        for (var i = 0; i < 100; i++)
        {
            var found = Inbox(to).Where(m => m.Subject!.Contains(subject)).ToList();
            if (found.Count >= count) return found[^1];
            await Task.Delay(100);
        }
        throw new TimeoutException($"No email '{subject}' for {to}");
    }

    /// <summary>Waits until everything asked for so far has been handled.</summary>
    private async Task QueueIsEmpty()
    {
        var done = new TaskCompletionSource();
        app.Services.GetRequiredService<EmailQueue>().Add((_, _) => { done.SetResult(); return Task.CompletedTask; });
        await done.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static Dictionary<string, object> Parts(MimeMessage message)
    {
        var link = message.TextBody!.Split('\n').Single(l => l.StartsWith("http")).Trim();
        Assert.StartsWith("http://localhost:5080/", link);
        var parts = link.Split('#')[1].Split('&').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => (object)Uri.UnescapeDataString(p[1]));
        parts["userId"] = int.Parse((string)parts["user"]);
        return parts;
    }

    private static object Reset(Dictionary<string, object> link, string password) => new { userId = link["userId"], token = link["token"], newPassword = password };

    [Fact]
    public async Task An_email_is_used_only_after_it_is_confirmed()
    {
        var (id, name, api) = await Person();
        var other = await app.SignIn(name, First);
        var email = name + "@khayaal.test";
        Assert.Equal("auth.wrong_password", (await api.Put("auth/email", new { newEmail = email, currentPassword = "wrong-one" })).Code);
        Assert.Equal("validation", (await api.Put("auth/email", new { newEmail = "not an email", currentPassword = First })).Code);
        Assert.Equal("validation", (await api.Put("auth/email", new { newEmail = "a@b.test\r\nBcc: x@y.test", currentPassword = First })).Code);

        var asked = (await api.Put("auth/email", new { newEmail = "typo" + email, currentPassword = First })).Body!;
        Assert.Equal((null, "typo" + email), ((string?)asked["email"], (string?)asked["pendingEmail"]));
        await api.Put("auth/email", new { newEmail = email, currentPassword = First });
        var anonymous = await app.Anonymous();
        Assert.Equal("auth.invalid", (await anonymous.Post("auth/login", new { userName = email, password = First })).Code);
        // The link sent to the mistyped address no longer counts.
        Assert.Equal("auth.link_invalid", (await api.Post("auth/confirm-email", Parts(await Received("typo" + email, "Confirm")))).Code);

        var message = await Received(email, "Confirm");
        Assert.Contains("Mai &lt;b&gt;Person", message.HtmlBody);
        var link = Parts(message);
        Assert.Equal("auth.link_invalid", (await api.Post("auth/confirm-email", new Dictionary<string, object>(link) { ["token"] = link["token"] + "x" })).Code);
        Assert.Equal(204, (await api.Post("auth/confirm-email", link)).Status);
        Assert.Equal("auth.link_invalid", (await api.Post("auth/confirm-email", link)).Code);

        // The browser that confirmed stays signed in, the other one does not.
        var me = (await api.Get("auth/session")).Body!["user"]!;
        Assert.Equal((email, null), ((string?)me["email"], (string?)me["pendingEmail"]));
        Assert.Equal(200, (await api.Post("auth/change-password", new { currentPassword = First, newPassword = Second })).Status);
        Assert.Equal(401, (await other.Get("menu")).Status);
        await app.SignIn(email.ToUpperInvariant(), Second);

        var log = await app.Db(db => db.AuditLogs.Include(a => a.Details).Where(a => a.EntityId == id.ToString() && a.EntityType == "User").ToListAsync());
        Assert.Contains(log, a => a.UserId == id && a.Details.Any(d => d.Field == "Email" && d.NewValue == email));
    }

    [Fact]
    public async Task An_email_belongs_to_one_person()
    {
        var (_, _, first, email) = await PersonWithEmail();
        Assert.Equal("user.email_same", (await first.Put("auth/email", new { newEmail = email, currentPassword = First })).Code);
        var (_, _, second) = await Person();
        Assert.Equal("user.email_taken", (await second.Put("auth/email", new { newEmail = email.ToUpperInvariant(), currentPassword = First })).Code);

        // Two people may wait for the same address; the first to confirm gets it.
        const string shared = "shared@khayaal.test";
        await first.Put("auth/email", new { newEmail = shared, currentPassword = First });
        var one = Parts(await Received(shared, "Confirm"));
        await second.Put("auth/email", new { newEmail = shared, currentPassword = First });
        var two = Parts(await Received(shared, "Confirm", 2));
        if (one["user"].Equals(two["user"])) one = Parts(Inbox(shared)[0]);
        Assert.Equal(204, (await first.Post("auth/confirm-email", one)).Status);
        Assert.Equal("user.email_taken", (await second.Post("auth/confirm-email", two)).Code);
        // The old address is told that a change was asked for.
        Assert.DoesNotContain("http", (await Received(email, "being changed")).TextBody);
    }

    [Fact]
    public async Task A_forgotten_password_is_replaced_by_a_link_that_works_once()
    {
        var (id, name, open, email) = await PersonWithEmail();
        var api = await app.Anonymous();
        for (var i = 0; i < 6; i++) await api.Post("auth/login", new { userName = name, password = "wrong-one" });
        Assert.Equal("auth.locked", (await api.Post("auth/login", new { userName = name, password = First })).Code);

        Assert.Equal(204, (await api.Post("auth/forgot-password", new { login = name })).Status);
        var link = Parts(await Received(email, "Reset"));
        Assert.Equal("validation", (await api.Post("auth/reset-password", Reset(link, "short"))).Code);
        Assert.Equal("auth.link_invalid", (await api.Post("auth/reset-password", new { userId = 1, token = link["token"], newPassword = Second })).Code);
        Assert.Equal(204, (await api.Post("auth/reset-password", Reset(link, Second))).Status);
        Assert.Equal("auth.link_invalid", (await api.Post("auth/reset-password", Reset(link, "Third-pass-3"))).Code);

        // Not locked any more, and every session from before has ended.
        await app.SignIn(name, Second);
        Assert.Equal(401, (await open.Get("menu")).Status);

        var log = await app.Db(db => db.AuditLogs.Include(a => a.Details).Where(a => a.EntityId == id.ToString() && a.EntityType == "User").ToListAsync());
        Assert.Contains(log, a => a.Action == "ResetRequested");
        Assert.Contains(log, a => a.UserId == id && a.Details.Any(d => d is { Field: "Password", NewValue: "changed" }));
        var token = (string)link["token"];
        Assert.DoesNotContain(log.SelectMany(a => a.Details), d => d.NewValue?.Contains(token) == true);
        foreach (var file in Directory.GetFiles(app.LogFolder))
        {
            using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            var text = await reader.ReadToEndAsync();
            Assert.DoesNotContain(token, text);
            Assert.DoesNotContain(token[..40], text);
            Assert.DoesNotContain(email, text);
        }
    }

    [Fact]
    public async Task Asking_for_a_reset_never_shows_who_has_an_account()
    {
        var (id, name, _, email) = await PersonWithEmail();
        var (_, without, _) = await Person();
        var api = await app.Anonymous();
        foreach (var login in new[] { "nobody-here", "nobody@khayaal.test", without, name, email, "' OR 1=1 --" })
        {
            var reply = await api.Post("auth/forgot-password", new { login });
            Assert.Equal((204, null), (reply.Status, reply.Body));
        }
        await QueueIsEmpty();
        // Asked twice, by name and by email, but only one was sent.
        Assert.Single(Inbox(email), m => m.Subject!.Contains("Reset"));

        var owner = await app.SignIn("owner");
        await owner.Post($"users/{id}/deactivate");
        var link = Parts(await Received(email, "Reset"));
        Assert.Equal("auth.link_invalid", (await api.Post("auth/reset-password", Reset(link, Second))).Code);
    }

    [Fact]
    public async Task A_reset_link_dies_when_the_email_changes()
    {
        var (_, name, api, email) = await PersonWithEmail();
        await api.Post("auth/forgot-password", new { login = name });
        var link = Parts(await Received(email, "Reset"));
        await api.Put("auth/email", new { newEmail = "new-" + email, currentPassword = First });
        Assert.Equal(204, (await api.Post("auth/confirm-email", Parts(await Received("new-" + email, "Confirm")))).Status);
        Assert.Equal("auth.link_invalid", (await api.Post("auth/reset-password", Reset(link, Second))).Code);
    }

    [Fact]
    public async Task Emails_use_the_language_of_the_person()
    {
        var (_, name, api) = await Person();
        await api.Put("auth/language", new { language = "ar" });
        await api.Put("auth/email", new { newEmail = name + "@khayaal.test", currentPassword = First });
        var message = await Received(name + "@khayaal.test", "تأكيد");
        Assert.Contains("dir=\"rtl\"", message.HtmlBody);
    }

    [Fact]
    public async Task An_archived_persons_email_is_free_and_the_restore_does_not_take_it_back()
    {
        var (id, _, _, email) = await PersonWithEmail();
        var owner = await app.SignIn("owner");
        await owner.Delete($"users/{id}");
        var (_, _, next) = await Person();
        await next.Put("auth/email", new { newEmail = email, currentPassword = First });
        Assert.Equal(204, (await next.Post("auth/confirm-email", Parts(await Received(email, "Confirm", 2)))).Status);
        Assert.Equal(200, (await owner.Post($"users/{id}/restore")).Status);
        Assert.Null(await app.Db(db => db.Users.Where(u => u.Id == id).Select(u => u.Email).SingleAsync()));
    }
}

public class LinkExpiryTests(AppFixture app) : IClassFixture<AppFixture>
{
    [Fact]
    public async Task A_link_stops_working_after_its_time()
    {
        var options = app.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value;
        Assert.Equal(TimeSpan.FromHours(2), options.TokenLifespan);
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await users.FindByNameAsync("cashier"))!;
        var token = await users.GeneratePasswordResetTokenAsync(user);
        options.TokenLifespan = TimeSpan.FromMilliseconds(1);
        await Task.Delay(50);
        var api = await app.Anonymous();
        Assert.Equal("auth.link_invalid", (await api.Post("auth/reset-password", new { userId = user.Id, token, newPassword = "Another-pass-1" })).Code);
    }
}

public sealed class BrokenMailFixture : AppFixture
{
    private sealed class Broken : IEmailSender
    {
        public bool Available => true;
        public Task SendAsync(Email email, CancellationToken ct) => throw new IOException("The mail server is down.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(s => s.AddSingleton<IEmailSender, Broken>());
    }
}

public class BrokenMailTests(BrokenMailFixture app) : IClassFixture<BrokenMailFixture>
{
    [Fact]
    public async Task A_confirmation_that_could_not_be_sent_leaves_nothing_waiting()
    {
        var api = await app.SignIn("cashier");
        Assert.Equal("mail.not_sent", (await api.Put("auth/email", new { newEmail = "a@khayaal.test", currentPassword = AppFixture.Password })).Code);
        Assert.Null((string?)(await api.Get("auth/session")).Body!["user"]!["pendingEmail"]);
        Assert.Equal(204, (await api.Post("auth/forgot-password", new { login = "cashier" })).Status);
    }
}

public sealed class NoMailFixture : AppFixture
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Mail:SiteAddress", "");
    }
}

public class NoMailTests(NoMailFixture app) : IClassFixture<NoMailFixture>
{
    [Fact]
    public async Task Without_mail_settings_the_app_says_so()
    {
        var api = await app.SignIn("cashier");
        Assert.False((bool)(await api.Get("auth/session")).Body!["canEmail"]!);
        Assert.Equal("mail.not_set_up", (await api.Post("auth/forgot-password", new { login = "cashier" })).Code);
        Assert.Equal("mail.not_set_up", (await api.Put("auth/email", new { newEmail = "a@khayaal.test", currentPassword = AppFixture.Password })).Code);
    }
}
