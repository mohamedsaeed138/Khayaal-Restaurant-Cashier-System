using ClosedXML.Excel;
using Xunit;

namespace Khayaal.Tests;

public class ListTests(AppFixture app) : IClassFixture<AppFixture>
{
    [Fact]
    public async Task Pages_cover_every_row_once_even_when_the_sort_column_is_equal()
    {
        var manager = await app.SignIn("manager");
        for (var i = 0; i < 23; i++) await manager.Post("materials", new { name = $"Same {i}", category = "Same", unit = "kg", lowStockThreshold = 1 });
        foreach (var dir in new[] { "asc", "desc" })
        {
            var seen = new List<int>();
            for (var page = 1; page <= 4; page++)
                seen.AddRange((await manager.Get($"materials?category=Same&sortBy=category&sortDir={dir}&pageSize=7&page={page}")).Items.Select(i => (int)i!["id"]!));
            Assert.Equal((23, 23), (seen.Count, seen.Distinct().Count()));
        }
    }

    [Theory]
    [InlineData("pageSize=100000", 25)]
    [InlineData("pageSize=0", 25)]
    [InlineData("pageSize=-5&page=-3", 25)]
    [InlineData("pageSize=100", 100)]
    public async Task Page_sizes_are_limited(string query, int expected)
    {
        var manager = await app.SignIn("manager");
        var body = (await manager.Get($"materials?{query}")).Body!;
        Assert.Equal((expected, 1), ((int)body["pageSize"]!, (int)body["page"]!));
    }

    [Theory]
    [InlineData("menu")]
    [InlineData("materials")]
    [InlineData("recipes")]
    [InlineData("bills")]
    [InlineData("purchases")]
    [InlineData("bookings")]
    [InlineData("reports/best-sales")]
    [InlineData("stock-movements")]
    [InlineData("users")]
    [InlineData("audit")]
    [InlineData("logs")]
    public async Task Sql_in_a_filter_is_only_text(string list)
    {
        var owner = await app.SignIn("owner");
        var evil = Uri.EscapeDataString("' OR 1=1; DROP TABLE Bills; --");
        var reply = await owner.Get($"{list}?search={evil}&category={evil}&sortBy={evil}&page=2147483647");
        Assert.Equal(200, reply.Status);
        Assert.Empty(reply.Items);
        Assert.Equal(200, (await owner.Get("bills")).Status);
    }

    [Fact]
    public async Task Names_that_look_like_sql_are_stored_as_typed()
    {
        var manager = await app.SignIn("manager");
        const string name = "O'Neil; DROP TABLE Users --";
        await manager.Post("materials", new { name, category = "Odd", unit = "kg", lowStockThreshold = 1 });
        Assert.Equal(name, (string)(await manager.Get("materials?category=Odd")).Items[0]!["name"]!);
    }

    [Theory]
    [InlineData("materials")]
    [InlineData("recipes")]
    [InlineData("bills")]
    [InlineData("purchases")]
    [InlineData("bookings")]
    [InlineData("best-sales")]
    public async Task Every_export_opens_in_both_languages(string name)
    {
        var manager = await app.SignIn("manager");
        await manager.Sell(1, 1, 35);
        foreach (var lang in new[] { "en", "ar" })
        {
            var response = await manager.Http.GetAsync($"/api/export/{name}?lang={lang}&offset=-120");
            using var book = new XLWorkbook(await response.Content.ReadAsStreamAsync());
            Assert.Equal(lang == "ar", book.Worksheet(1).RightToLeft);
            if (name == "bills") Assert.Equal(35d, book.Worksheet(1).Cell(2, 3).GetDouble());
        }
    }
}
