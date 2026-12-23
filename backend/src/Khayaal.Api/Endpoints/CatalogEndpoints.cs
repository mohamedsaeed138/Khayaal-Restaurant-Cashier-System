using Khayaal.Api.Http;
using Khayaal.Application;
using Khayaal.Application.Features;

namespace Khayaal.Api.Endpoints;

public static class CatalogEndpoints
{
    public static void MapCatalog(this RouteGroupBuilder api)
    {
        var menu = api.MapGroup("/menu");
        menu.MapGet("/", ([AsParameters] ListQuery q, MenuService s, CancellationToken ct) => s.ListAsync(q, ct)).RequirePermission(Permissions.MenuView);
        menu.MapGet("/categories", (MenuService s, CancellationToken ct) => s.CategoriesAsync(ct)).RequirePermission(Permissions.MenuView);
        // A new photo gets a new name, so browsers may keep this one.
        menu.MapGet("/images/{id:int}/{name}", (int id, string name, IMenuPhotoStorage photos, HttpContext http) =>
        {
            if (photos.Open(id, name) is not { } photo) return Results.NotFound();
            http.Response.Headers.CacheControl = "private, max-age=2592000, immutable";
            return Results.File(photo, "image/webp");
        }).RequirePermission(Permissions.MenuView);
        menu.MapPost("/", async (SaveMenuItem r, MenuService s, CancellationToken ct) => (await s.CreateAsync(r, ct)).ToHttp()).RequirePermission(Permissions.MenuManage);
        menu.MapPut("/{id:int}", async (int id, SaveMenuItem r, MenuService s, CancellationToken ct) => (await s.UpdateAsync(id, r, ct)).ToHttp()).RequirePermission(Permissions.MenuManage);
        menu.MapPut("/{id:int}/image", async (int id, IFormFile file, MenuService s, IConfiguration config, CancellationToken ct) =>
        {
            if (file.Length == 0 || file.Length > config.GetValue("UploadLimits:MenuPhotoMaxBytes", 8L * 1024 * 1024)) return ((Domain.Result)new Domain.Error("menu.bad_image")).ToHttp();
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, ct);
            return (await s.SetImageAsync(id, buffer.ToArray(), ct)).ToHttp();
        }).RequirePermission(Permissions.MenuManage).DisableAntiforgery(); // the app-wide check in Program.cs covers it
        menu.MapDelete("/{id:int}", async (int id, MenuService s, CancellationToken ct) => (await s.DeleteAsync(id, ct)).ToHttp()).RequirePermission(Permissions.MenuManage);
        menu.MapPost("/{id:int}/restore", async (int id, MenuService s, CancellationToken ct) => (await s.RestoreAsync(id, ct)).ToHttp()).RequirePermission(Permissions.Restore);

        var materials = api.MapGroup("/materials");
        materials.MapGet("/", ([AsParameters] MaterialQuery q, MaterialService s, CancellationToken ct) => s.ListAsync(q, ct)).RequirePermission(Permissions.MaterialsView);
        materials.MapGet("/categories", (MaterialService s, CancellationToken ct) => s.CategoriesAsync(ct)).RequirePermission(Permissions.MaterialsView);
        materials.MapPost("/", async (SaveMaterial r, MaterialService s, CancellationToken ct) => (await s.CreateAsync(r, ct)).ToHttp()).RequirePermission(Permissions.MaterialsManage);
        materials.MapPut("/{id:int}", async (int id, SaveMaterial r, MaterialService s, CancellationToken ct) => (await s.UpdateAsync(id, r, ct)).ToHttp()).RequirePermission(Permissions.MaterialsManage);
        materials.MapDelete("/{id:int}", async (int id, MaterialService s, CancellationToken ct) => (await s.DeleteAsync(id, ct)).ToHttp()).RequirePermission(Permissions.MaterialsManage);
        materials.MapPost("/{id:int}/restore", async (int id, MaterialService s, CancellationToken ct) => (await s.RestoreAsync(id, ct)).ToHttp()).RequirePermission(Permissions.Restore);
        materials.MapPost("/{id:int}/adjust", async (int id, AdjustStock r, MaterialService s, CancellationToken ct) => (await s.AdjustAsync(id, r, ct)).ToHttp()).RequirePermission(Permissions.StockManage);
        api.MapGet("/stock-movements", ([AsParameters] MovementQuery q, MaterialService s, CancellationToken ct) => s.MovementsAsync(q, ct)).RequirePermission(Permissions.StockManage);

        var recipes = api.MapGroup("/recipes");
        recipes.MapGet("/", ([AsParameters] RecipeQuery q, RecipeService s, CancellationToken ct) => s.ListAsync(q, ct)).RequirePermission(Permissions.RecipesView);
        recipes.MapPost("/", async (SaveRecipe r, RecipeService s, CancellationToken ct) => (await s.CreateAsync(r, ct)).ToHttp()).RequirePermission(Permissions.RecipesManage);
        recipes.MapPut("/{id:int}", async (int id, SaveRecipe r, RecipeService s, CancellationToken ct) => (await s.UpdateAsync(id, r, ct)).ToHttp()).RequirePermission(Permissions.RecipesManage);
        recipes.MapDelete("/{id:int}", async (int id, RecipeService s, CancellationToken ct) => (await s.DeleteAsync(id, ct)).ToHttp()).RequirePermission(Permissions.RecipesManage);
        recipes.MapPost("/{id:int}/restore", async (int id, RecipeService s, CancellationToken ct) => (await s.RestoreAsync(id, ct)).ToHttp()).RequirePermission(Permissions.Restore);
    }
}
