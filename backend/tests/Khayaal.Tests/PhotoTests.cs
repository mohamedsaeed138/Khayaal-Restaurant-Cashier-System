using System.Net.Http.Headers;
using Khayaal.Application;
using Khayaal.Application.Features;
using Khayaal.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace Khayaal.Tests;

public class PhotoTests(AppFixture app) : IClassFixture<AppFixture>
{
    private static byte[] Picture(int width = 2000, int height = 1000)
    {
        using var bitmap = new SKBitmap(width, height);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 90);
        return data.ToArray();
    }

    private static Task<Reply> Upload(Api api, int item, byte[] bytes)
    {
        var part = new ByteArrayContent(bytes);
        part.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return api.Put($"menu/{item}/image", new MultipartFormDataContent { { part, "file", "../../evil.png" } });
    }

    private static async Task<int> Item(Api api) => (await api.Post("menu", new { name = AppFixture.Unique("Photo"), category = "Pics", price = 5 })).Id;
    private Task<string?> Name(int item) => app.Db(db => db.MenuItems.WithDeleted().Where(i => i.Id == item).Select(i => i.PhotoName).SingleAsync());
    private string[] Files(int item) => Path.Combine(app.StorageFolder, "menu-photos", $"{item}") is var folder && Directory.Exists(folder) ? [.. Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!)] : [];

    [Fact]
    public async Task Photos_are_files_and_replacing_one_removes_the_old()
    {
        var manager = await app.SignIn("manager");
        var item = await Item(manager);
        Assert.Equal("menu.bad_image", (await Upload(manager, item, "<script>alert(1)</script>"u8.ToArray())).Code);
        Assert.Empty(Files(item));

        Assert.Equal(204, (await Upload(manager, item, Picture())).Status);
        var first = await Name(item);
        Assert.Equal([first!], Files(item));
        using var saved = SKBitmap.Decode(await manager.Http.GetByteArrayAsync($"/api/menu/images/{item}/{first}"));
        Assert.Equal((640, 320), (saved.Width, saved.Height));

        Assert.Equal(204, (await Upload(manager, item, Picture(50, 50))).Status);
        var second = await Name(item);
        Assert.NotEqual(first, second);
        Assert.Equal([second!], Files(item));
        Assert.Equal(404, (await manager.Get($"menu/images/{item}/{first}")).Status);
        Assert.Equal(401, (await (await app.Anonymous()).Get($"menu/images/{item}/{second}")).Status);
    }

    [Fact]
    public async Task Every_sample_item_has_a_photo()
    {
        var cashier = await app.SignIn("cashier");
        var samples = await app.Db(db => db.MenuItems.Where(i => i.Category != "Pics").Select(i => new { i.Id, i.Name, i.PhotoName }).ToListAsync());
        Assert.Equal(11, samples.Count);
        foreach (var item in samples)
        {
            Assert.True(item.PhotoName is not null, $"{item.Name} has no photo");
            var photo = (await cashier.Get($"menu/images/{item.Id}/{item.PhotoName}")).Raw;
            Assert.Equal("image/webp", photo.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task A_photo_whose_item_could_not_be_saved_leaves_no_file()
    {
        var manager = await app.SignIn("manager");
        var item = await Item(manager);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDb>();
        // This copy is read first, then someone else changes the item, so saving the photo must fail.
        await db.MenuItems.SingleAsync(i => i.Id == item);
        await app.Db(other => other.Database.ExecuteSqlAsync($"UPDATE MenuItems SET Price = 6 WHERE Id = {item}"));
        var result = await scope.ServiceProvider.GetRequiredService<MenuService>().SetImageAsync(item, Picture(50, 50), default);
        Assert.Equal("changed_by_other", result.Error!.Code);
        Assert.Empty(Files(item));
    }

    [Theory]
    [InlineData("..%2F..%2Fkeys%2Fkey.xml")]
    [InlineData("..%5C..%5Cappsettings.json")]
    [InlineData("C:%5CWindows%5Cwin.ini")]
    [InlineData("0123456789abcdef0123456789abcdef.webp%0A")]
    [InlineData("0123456789abcdef0123456789abcdef.xml")]
    public async Task A_request_cannot_reach_other_files(string name)
    {
        var manager = await app.SignIn("manager");
        Assert.InRange((await manager.Get($"menu/images/1/{name}")).Status, 400, 404);
    }

    [Fact]
    public void Paths_never_leave_their_folder()
    {
        var folder = Path.Combine(app.StorageFolder, "menu-photos");
        Assert.NotNull(StorageRoot.Inside(folder, "1", "a.webp"));
        Assert.Null(StorageRoot.Inside(folder, "..", "keys", "a.xml"));
        Assert.Null(StorageRoot.Inside(folder, "..", "menu-photos-other", "a.webp"));
        Assert.Null(StorageRoot.Inside(folder, "C:\\Windows\\win.ini"));
    }

    [Fact]
    public void A_folder_that_cannot_be_used_stops_the_app_with_a_clear_message()
    {
        var file = Path.Combine(app.StorageFolder, "not-a-folder");
        File.WriteAllText(file, "");
        Assert.Contains("FileStorage:RootPath", Assert.Throws<InvalidOperationException>(new StorageRoot(file).Prepare).Message);
    }
}

public class PhotoCleanupTests(AppFixture app) : IClassFixture<AppFixture>
{
    [Fact]
    public async Task Cleanup_removes_only_old_photos_nobody_uses()
    {
        var photos = app.Services.GetRequiredService<IMenuPhotoStorage>();
        var cleanup = app.Services.GetRequiredService<UnusedPhotoCleanup>();
        async Task<string> Add(int item, bool use)
        {
            var name = await photos.SaveAsync(item, [1], default);
            if (use) await app.Db(db => db.Database.ExecuteSqlAsync($"UPDATE MenuItems SET PhotoName = {name} WHERE Id = {item}"));
            return name;
        }
        bool Exists(int item, string name) { using var file = photos.Open(item, name); return file is not null; }

        string used = await Add(1, true), archived = await Add(2, true), unused = await Add(1, false);
        await app.Db(db => db.Database.ExecuteSqlAsync($"UPDATE MenuItems SET IsDeleted = 1 WHERE Id = 2"));
        Assert.Equal(0, await cleanup.SweepAsync(default));
        Assert.True(Exists(1, unused));

        app.Clock.Offset = TimeSpan.FromHours(25);
        // The unused one, and the two sample photos that items 1 and 2 no longer point to.
        Assert.Equal(3, await cleanup.SweepAsync(default));
        Assert.Equal((true, true, false), (Exists(1, used), Exists(2, archived), Exists(1, unused)));
        var others = await app.Db(db => db.MenuItems.Where(i => i.Id > 2).Select(i => new { i.Id, i.PhotoName }).ToListAsync());
        Assert.Equal(9, others.Count);
        Assert.All(others, i => Assert.True(Exists(i.Id, i.PhotoName!)));
    }
}
