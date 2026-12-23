using System.Reflection;

namespace Khayaal.Application;

public static class Roles
{
    public const string Owner = "Owner", Manager = "Manager", Cashier = "Cashier";
    public static readonly string[] All = [Owner, Manager, Cashier];
}

/// <summary>Every action the API can guard, and the single place that says which role may do it.</summary>
public static class Permissions
{
    public const string BillsCreate = "Bills.Create", BillsViewOwn = "Bills.ViewOwn", BillsViewAll = "Bills.ViewAll",
        BillsVoid = "Bills.Void", BillsRequestVoid = "Bills.RequestVoid", StockOverride = "Bills.StockOverride",
        BookingsManage = "Bookings.Manage", TablesManage = "Tables.Manage",
        MenuView = "Menu.View", MenuManage = "Menu.Manage",
        MaterialsView = "Materials.View", MaterialsManage = "Materials.Manage",
        RecipesView = "Recipes.View", RecipesManage = "Recipes.Manage",
        StockManage = "Stock.Manage", PurchasesManage = "Purchases.Manage",
        ReportsView = "Reports.View", Export = "Data.Export", Restore = "Data.Restore",
        UsersManage = "Users.Manage", SettingsManage = "Settings.Manage",
        AuditView = "Audit.View", LogsView = "Logs.View", Account = "Account.Own";

    private static readonly HashSet<string> Everyone =
        [BillsCreate, BillsViewOwn, BillsRequestVoid, BookingsManage, MenuView, MaterialsView, RecipesView, Account];

    private static readonly HashSet<string> OwnerOnly = [UsersManage, SettingsManage, AuditView, LogsView];

    public static readonly IReadOnlyList<string> All = [.. typeof(Permissions)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f is { IsLiteral: true }).Select(f => (string)f.GetRawConstantValue()!)];

    public static IReadOnlySet<string> For(string? role) => role switch
    {
        Roles.Owner => All.ToHashSet(),
        Roles.Manager => All.Except(OwnerOnly).ToHashSet(),
        Roles.Cashier => Everyone,
        _ => new HashSet<string>(),
    };
}
