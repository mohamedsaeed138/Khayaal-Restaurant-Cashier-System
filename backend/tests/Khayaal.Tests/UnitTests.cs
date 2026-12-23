using System.Collections;
using System.Reflection;
using Khayaal.Application;
using Khayaal.Domain;
using Khayaal.Infrastructure.Persistence;
using Xunit;

namespace Khayaal.Tests;

public class UnitTests
{
    private static MenuItem Item(decimal price) => new() { Id = 1, Name = "Tea", Category = "Hot", Price = price };

    [Fact]
    public void A_bill_total_is_the_sum_of_its_lines_with_nothing_added()
    {
        var bill = new Bill { CashierName = "A", CurrencyCode = "EGP", CashReceived = 100 };
        bill.AddLine(Item(12.50m), 12.50m, 3);
        bill.AddLine(Item(20m), 20m, 1);
        Assert.Equal(57.50m, bill.Total);
        Assert.Equal(42.50m, bill.ChangeDue);
    }

    [Fact]
    public void A_bill_can_be_voided_once()
    {
        var bill = new Bill { CashierName = "A", CurrencyCode = "EGP" };
        Assert.True(bill.Void("wrong", false, 1, null, DateTime.UtcNow).Ok);
        Assert.Equal("bill.already_voided", bill.Void("again", true, 2, null, DateTime.UtcNow).Error!.Code);
        Assert.Equal("wrong", bill.VoidReason);
    }

    [Theory]
    [InlineData("EGP", "1.005", "1.01")]
    [InlineData("KWD", "1.0005", "1.001")]
    public void Money_rounds_to_the_currency_decimals(string code, string amount, string expected) =>
        Assert.Equal(Dec(expected), Currency.Find(code)!.Round(Dec(amount)));

    private static decimal Dec(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void Every_currency_fits_the_database_and_is_listed_once()
    {
        Assert.All(Currency.All, c => Assert.InRange(c.Decimals, 0, 3));
        Assert.Equal(Currency.All.Count, Currency.All.Select(c => c.Code).Distinct().Count());
    }

    [Fact]
    public void Stock_moves_leave_a_running_balance()
    {
        var m = new RawMaterial { Name = "Milk", Category = "Dairy", Unit = "l" };
        m.Move(10, StockMovementType.Adjustment);
        var sale = m.Move(-3, StockMovementType.Sale);
        Assert.Equal((7m, 7m, -3m), (m.Quantity, sale.BalanceAfter, sale.Change));
    }

    [Fact]
    public void Unknown_roles_can_do_nothing()
    {
        Assert.Empty(Permissions.For("Developer"));
        Assert.Empty(Permissions.For(null));
        Assert.Equal(Permissions.All.Count, Permissions.For(Roles.Owner).Count);
    }

    [Fact]
    public void Every_sort_ends_with_the_id_so_pages_never_overlap()
    {
        var maps = new[] { typeof(IAppDb).Assembly, typeof(AppDbContext).Assembly }.SelectMany(a => a.GetTypes())
            .Where(t => !t.ContainsGenericParameters)
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.FieldType.IsGenericType && f.FieldType.GetGenericTypeDefinition() == typeof(SortMap<>)).ToList();
        Assert.True(maps.Count >= 8);
        foreach (var field in maps)
        {
            var map = field.GetValue(null)!;
            var type = field.FieldType.GetGenericArguments()[0];
            var empty = ((IEnumerable)Array.CreateInstance(type, 0)).AsQueryable();
            var keys = ((IEnumerable<string>)map.GetType().GetProperty("Keys")!.GetValue(map)!).Append("nonsense; DROP TABLE Bills");
            foreach (var key in keys)
            {
                var sorted = (IQueryable)map.GetType().GetMethod("Apply")!.Invoke(map, [empty, new ListQuery { SortBy = key }])!;
                Assert.StartsWith("ThenBy", ((System.Linq.Expressions.MethodCallExpression)sorted.Expression).Method.Name);
            }
        }
    }

    [Fact]
    public void Layers_only_reference_inward()
    {
        static string[] Refs(Assembly a) => [.. a.GetReferencedAssemblies().Select(r => r.Name!)];
        var domain = Refs(typeof(Bill).Assembly);
        Assert.DoesNotContain(domain, n => n.StartsWith("Khayaal") || n.StartsWith("Microsoft."));
        Assert.Equal(["Khayaal.Domain"], Refs(typeof(IAppDb).Assembly).Where(n => n.StartsWith("Khayaal")));
        Assert.DoesNotContain("Khayaal.Api", Refs(typeof(AppDbContext).Assembly));
    }
}
