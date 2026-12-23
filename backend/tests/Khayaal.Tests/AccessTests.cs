using Khayaal.Api.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Khayaal.Tests;

public class AccessTests(AppFixture app) : IClassFixture<AppFixture>
{
    // The agreed role table, written out by hand so it does not simply repeat the code. O owner, M manager, C cashier.
    private const string Table = """
        OMC POST auth/logout
        OMC POST auth/change-password
        OMC PUT auth/language
        OMC PUT auth/email
        OMC POST approvals
        O   GET users
        O   POST users
        O   PUT users/{id}
        O   POST users/{id}/reset-password
        O   POST users/{id}/activate
        O   POST users/{id}/deactivate
        O   DELETE users/{id}
        O   POST users/{id}/restore
        OMC GET menu
        OMC GET menu/categories
        OMC GET menu/images/{id}/{name}
        OM  POST menu
        OM  PUT menu/{id}
        OM  PUT menu/{id}/image
        OM  DELETE menu/{id}
        OM  POST menu/{id}/restore
        OMC GET materials
        OMC GET materials/categories
        OM  POST materials
        OM  PUT materials/{id}
        OM  DELETE materials/{id}
        OM  POST materials/{id}/restore
        OM  POST materials/{id}/adjust
        OM  GET stock-movements
        OMC GET recipes
        OM  POST recipes
        OM  PUT recipes/{id}
        OM  DELETE recipes/{id}
        OM  POST recipes/{id}/restore
        OMC POST orders/check
        OMC GET bills
        OMC GET bills/{id}
        OMC POST bills
        OMC POST bills/{id}/void
        OM  GET purchases
        OM  POST purchases
        OM  POST purchases/{id}/reverse
        OMC GET tables
        OM  POST tables
        OM  DELETE tables/{id}
        OM  POST tables/{id}/restore
        OMC GET bookings
        OMC POST bookings
        OMC PUT bookings/{id}
        OMC POST bookings/{id}/cancel
        OM  GET reports/best-sales
        OMC GET settings
        O   PUT settings
        O   GET audit
        O   GET logs
        OMC POST logs/client
        OM  GET export/materials
        OM  GET export/recipes
        OM  GET export/bills
        OM  GET export/purchases
        OM  GET export/bookings
        OM  GET export/best-sales
        """;

    private static readonly (string Roles, string Method, string Path)[] Rules =
        [.. Table.Split('\n', StringSplitOptions.TrimEntries).Select(l => (l[..3], l[4..].Split(' ')[0], l[4..].Split(' ')[1]))];

    private IEnumerable<RouteEndpoint> Endpoints() =>
        app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().Where(e => e.RoutePattern.RawText!.StartsWith("/api"));

    [Fact]
    public void Every_endpoint_has_a_permission_and_is_in_the_role_table()
    {
        string[] open = ["GET auth/session", "POST auth/login", "POST auth/forgot-password", "POST auth/reset-password", "POST auth/confirm-email", " {**path}"];
        foreach (var e in Endpoints())
        {
            var name = $"{e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods[0]} {e.RoutePattern.RawText!["/api/".Length..].Replace(":int", "").TrimEnd('/')}";
            if (e.Metadata.GetMetadata<IAllowAnonymous>() is not null) { Assert.Contains(name, open); continue; }
            Assert.Contains(e.Metadata.GetOrderedMetadata<AuthorizationPolicy>().SelectMany(p => p.Requirements), r => r is PermissionRequirement);
            Assert.Contains(Rules, r => $"{r.Method} {r.Path}" == name);
        }
    }

    [Theory]
    [InlineData("owner", 'O')]
    [InlineData("manager", 'M')]
    [InlineData("cashier", 'C')]
    [InlineData(null, ' ')]
    public async Task Each_role_can_do_exactly_what_was_agreed(string? user, char letter)
    {
        var api = user is null ? await app.Anonymous() : await app.SignIn(user);
        var wrong = new List<string>();
        foreach (var (roles, method, path) in Rules.OrderBy(r => r.Path == "auth/logout"))
        {
            object? body = path.EndsWith("/image") ? new MultipartFormDataContent { { new ByteArrayContent([1]), "file", "a.png" } } : method is "POST" or "PUT" ? new { } : null;
            var reply = await api.Send(new HttpMethod(method), path.Replace("{id}", "999999"), body);
            var allowed = letter != ' ' && roles.Contains(letter);
            var ok = user is null ? reply.Status == 401 : allowed ? reply.Status is not (401 or 403 or >= 500) : reply.Status == 403;
            if (!ok) wrong.Add($"{method} {path} gave {reply.Status}");
        }
        Assert.Empty(wrong);
    }

    [Fact]
    public async Task A_cashier_sees_only_their_own_bills_and_no_deleted_records()
    {
        var manager = await app.SignIn("manager");
        var cashier = await app.SignIn("cashier");
        var theirs = (await manager.Sell(1, 1, 35)).Id;
        var own = (await cashier.Sell(1, 1, 35)).Id;
        Assert.Equal(404, (await cashier.Get($"bills/{theirs}")).Status);
        Assert.Equal(404, (await cashier.Post($"bills/{theirs}/void", new { reason = "x", wasPrepared = false })).Status);
        var listed = (await cashier.Get("bills?pageSize=100")).Items.Select(b => (int)b!["id"]!).ToList();
        Assert.Contains(own, listed);
        Assert.DoesNotContain(theirs, listed);
        Assert.Equal(403, (await cashier.Get("menu?deleted=true")).Status);
        Assert.Equal(200, (await manager.Get("menu?deleted=true")).Status);
    }

    [Fact]
    public async Task Requests_without_the_antiforgery_header_are_refused()
    {
        var manager = await app.SignIn("manager");
        Assert.Equal("auth.csrf", (await manager.Send(HttpMethod.Post, "tables", csrf: false)).Code);
    }

    [Fact]
    public async Task A_new_person_must_replace_their_password_before_anything_else()
    {
        var owner = await app.SignIn("owner");
        var id = (await owner.Post("users", new { userName = "newbie", fullName = "New Person", role = "Manager", password = "Temporary-1" })).Id;
        Assert.Equal("user.name_taken", (await owner.Post("users", new { userName = "NEWBIE", fullName = "Other", role = "Cashier", password = "Temporary-1" })).Code);

        var person = await app.SignIn("newbie", "Temporary-1");
        Assert.Equal(403, (await person.Get("menu")).Status);
        Assert.Equal("auth.wrong_password", (await person.Post("auth/change-password", new { currentPassword = "Nope-nope-1", newPassword = "My-own-pass-1" })).Code);
        Assert.Equal(200, (await person.Post("auth/change-password", new { currentPassword = "Temporary-1", newPassword = "My-own-pass-1" })).Status);
        Assert.Equal(200, (await person.Get("menu")).Status);

        // Changing the role, resetting the password and leaving all cut off open sessions on the next request.
        await owner.Put($"users/{id}", new { fullName = "New Person", role = "Cashier" });
        Assert.Equal(401, (await person.Get("menu")).Status);
        person = await app.SignIn("newbie", "My-own-pass-1");
        await owner.Post($"users/{id}/reset-password", new { password = "Temporary-2" });
        Assert.Equal(401, (await person.Get("auth/session")) is var s && s.Body!["user"] is null ? 401 : 200);
        person = await app.SignIn("newbie", "Temporary-2");
        await owner.Post($"users/{id}/deactivate");
        Assert.Equal(401, (await person.Post("auth/change-password", new { currentPassword = "Temporary-2", newPassword = "My-own-pass-2" })).Status);
        var gone = await app.Anonymous();
        Assert.Equal("auth.invalid", (await gone.Post("auth/login", new { userName = "newbie", password = "Temporary-2" })).Code);

        Assert.Equal(200, (await owner.Delete($"users/{id}")).Status);
        Assert.Equal(200, (await owner.Post($"users/{id}/restore")).Status);
        Assert.False(await app.Db(db => db.Users.Where(u => u.Id == id).Select(u => u.IsActive).SingleAsync()));
    }

    [Fact]
    public async Task Owners_cannot_lock_everyone_out()
    {
        var owner = await app.SignIn("owner");
        var me = (int)(await owner.Get("auth/session")).Body!["user"]!["id"]!;
        Assert.Equal("user.own_role", (await owner.Put($"users/{me}", new { fullName = "Omar Owner", role = "Cashier" })).Code);
        Assert.Equal("user.self", (await owner.Post($"users/{me}/deactivate")).Code);
        Assert.Equal("user.self", (await owner.Delete($"users/{me}")).Code);
        var system = await app.Db(db => db.Users.Where(u => u.UserName == "system").Select(u => u.Id).SingleAsync());
        Assert.Equal(404, (await owner.Post($"users/{system}/activate")).Status);
    }

    [Fact]
    public async Task Two_owners_removing_each_other_leave_one()
    {
        var owner = await app.SignIn("owner");
        var me = (int)(await owner.Get("auth/session")).Body!["user"]!["id"]!;
        var other = (await owner.Post("users", new { userName = "owner2", fullName = "Second Owner", role = "Owner", password = "Temporary-1" })).Id;
        var second = await app.SignIn("owner2", "Temporary-1");
        await second.Post("auth/change-password", new { currentPassword = "Temporary-1", newPassword = "My-own-pass-1" });
        var replies = await Task.WhenAll(owner.Post($"users/{other}/deactivate"), second.Post($"users/{me}/deactivate"));
        Assert.Single(replies, r => r.Status == 200);
        Assert.Equal(1, await app.Db(db => db.Users.CountAsync(u => u.Role == "Owner" && u.IsActive)));
        // Put things back for the other tests in this class.
        await app.Db(db => db.Database.ExecuteSqlAsync($"UPDATE Users SET IsActive = 1 WHERE Id = {me}"));
    }

    [Fact]
    public async Task Too_many_wrong_passwords_lock_the_account()
    {
        var owner = await app.SignIn("owner");
        await owner.Post("users", new { userName = "forgetful", fullName = "Forgetful", role = "Cashier", password = "Temporary-1" });
        var api = await app.Anonymous();
        var codes = new List<string?>();
        for (var i = 0; i < 12 && codes.LastOrDefault() != "auth.locked"; i++) codes.Add((await api.Post("auth/login", new { userName = "forgetful", password = "wrong-one" })).Code);
        Assert.Equal("auth.locked", codes[^1]);
        Assert.Equal("auth.locked", (await api.Post("auth/login", new { userName = "forgetful", password = "Temporary-1" })).Code);
    }
}
