using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NutriLife.Api;

// US21 - Povezava recepta z nakupovalnim seznamom
// Sestavine recepta (ali celotnega nacrta obrokov) se dodajo na seznam iz ShoppingEndpoints (US20).
// Ce je enaka sestavina ze na seznamu (in se ni kupljena), se kolicina sesteje.
public static class RecipeShoppingEndpoints
{
    public static void MapRecipeShoppingEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/shopping")
            .WithTags("Shopping");

        group.MapPost("/from-recipe", (
            RecipeToShoppingRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            RecipeShoppingService recipeShoppingService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            if (string.IsNullOrWhiteSpace(request.RecipeId))
                return Results.BadRequest(new { message = "Manjka recipeId." });

            if (request.Servings is not null &&
                (request.Servings < 1 || request.Servings > MealPlanService.MaxServings))
            {
                return Results.BadRequest(new
                {
                    message = $"Število porcij mora biti med 1 in {MealPlanService.MaxServings}."
                });
            }

            var result = recipeShoppingService.AddRecipe(user.Id, request.RecipeId.Trim(), request.Servings);

            return result is null
                ? Results.NotFound(new { message = "Recept ne obstaja." })
                : Results.Ok(result);
        })
        .WithName("AddRecipeToShoppingList")
        .WithSummary("Dodajanje sestavin recepta na nakupovalni seznam (US21)");

        // Vse sestavine iz nacrta obrokov (US19) za izbrano obdobje
        group.MapPost("/from-meal-plan", (
            DateOnly? from,
            DateOnly? to,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            RecipeShoppingService recipeShoppingService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var (start, end) = MealPlanService.ResolvePeriod(from, to, today);

            var error = MealPlanService.ValidatePeriod(start, end);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            return Results.Ok(recipeShoppingService.AddMealPlan(user.Id, start, end));
        })
        .WithName("AddMealPlanToShoppingList")
        .WithSummary("Dodajanje sestavin iz načrta obrokov na nakupovalni seznam (US21)");
    }

    private static UserAccount? GetUser(string? authorization, AuthService authService)
    {
        if (string.IsNullOrWhiteSpace(authorization) ||
            !authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = authorization["Bearer ".Length..].Trim();
        return authService.GetUserByToken(token);
    }
}

public record RecipeToShoppingRequest(
    string? RecipeId,
    int? Servings);

public record ShoppingImportResult(
    string Source,
    int IngredientCount,
    ShoppingItem[] Added,
    ShoppingItem[] Updated);

public sealed class RecipeShoppingService
{
    private readonly NutriLifeStore _store;
    private readonly ShoppingService _shopping;
    private readonly MealPlanService _mealPlan;

    public RecipeShoppingService(
        NutriLifeStore store,
        ShoppingService shopping,
        MealPlanService mealPlan)
    {
        _store = store;
        _shopping = shopping;
        _mealPlan = mealPlan;
    }

    // servings = null -> stevilo porcij, kot ga ima recept
    public ShoppingImportResult? AddRecipe(Guid userId, string recipeId, int? servings)
    {
        var recipe = _store.GetRecipe(recipeId);
        if (recipe is null)
            return null;

        var portions = servings ?? recipe.Servings;
        var needs = ScaleIngredients(recipe, portions);

        return AddNeeds(userId, needs, recipe.Id, $"Recept: {recipe.Name} ({portions} porc.)");
    }

    public ShoppingImportResult AddMealPlan(Guid userId, DateOnly from, DateOnly to)
    {
        var needs = new List<IngredientNeed>();

        foreach (var entry in _mealPlan.GetEntries(userId, from, to))
        {
            var recipe = _store.GetRecipe(entry.RecipeId);
            if (recipe is not null)
                needs.AddRange(ScaleIngredients(recipe, entry.Servings));
        }

        return AddNeeds(userId, needs, null, $"Načrt obrokov {from:yyyy-MM-dd} do {to:yyyy-MM-dd}");
    }

    public IngredientNeed[] ScaleIngredients(Recipe recipe, int servings)
    {
        var factor = recipe.Servings <= 0 ? 1m : servings / (decimal)recipe.Servings;

        return recipe.Ingredients
            .Select(ingredient =>
            {
                var product = _store.GetProduct(ingredient.ProductId);
                return new IngredientNeed(
                    ingredient.ProductId,
                    product?.Name ?? ingredient.ProductId,
                    Math.Round(ingredient.Grams * factor, 1),
                    product?.Unit ?? "g");
            })
            .ToArray();
    }

    private ShoppingImportResult AddNeeds(
        Guid userId,
        IEnumerable<IngredientNeed> needs,
        string? recipeId,
        string source)
    {
        // Enake sestavine (ime + enota) zdruzimo v eno postavko
        var merged = needs
            .GroupBy(n => (Name: n.Name.ToLowerInvariant(), Unit: n.Unit.ToLowerInvariant()))
            .Select(g => g.First() with { Amount = g.Sum(n => n.Amount) })
            .ToArray();

        var added = new List<ShoppingItem>();
        var updated = new List<ShoppingItem>();

        foreach (var need in merged)
        {
            var existing = _shopping.GetAll(userId).FirstOrDefault(item =>
                !item.IsPurchased &&
                item.Name.Equals(need.Name, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(item.Unit, need.Unit, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                var result = _shopping.Update(
                    userId,
                    existing.Id,
                    existing.Name,
                    existing.Quantity + need.Amount,
                    existing.Unit);

                if (result is not null)
                    updated.Add(result);
            }
            else
            {
                added.Add(_shopping.Add(userId, need.Name, need.Amount, need.Unit, recipeId));
            }
        }

        return new ShoppingImportResult(source, merged.Length, added.ToArray(), updated.ToArray());
    }
}
