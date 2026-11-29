using Microsoft.AspNetCore.Http.HttpResults;

namespace NutriLife.Api;

public static class NutriLifeEndpoints
{
    public static IEndpointRouteBuilder MapNutriLifeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/products", (NutriLifeStore store) => Results.Ok(store.GetProducts()));

        endpoints.MapGet("/api/products/{id}", (string id, NutriLifeStore store) =>
        {
            var product = store.GetProduct(id);
            return product is null ? Results.NotFound(new ApiError("Product not found.")) : Results.Ok(product);
        });

        endpoints.MapPut("/api/users/{userId}/goal", (string userId, GoalRequest request, NutriLifeStore store) =>
            store.SetGoal(userId, request.Goal)
                ? Results.NoContent()
                : Results.BadRequest(new ApiError("User ID or dietary goal is invalid.")));

        endpoints.MapGet("/api/users/{userId}/goal", (string userId, NutriLifeStore store) =>
        {
            var goal = store.GetGoal(userId);
            return goal is null ? Results.NotFound(new ApiError("Dietary goal not found.")) : Results.Ok(goal);
        });

        endpoints.MapGet("/api/recipes", (string? q, string? ingredient, string? restriction, NutriLifeStore store) =>
            Results.Ok(store.GetRecipes(q, ingredient, restriction)));

        endpoints.MapGet("/api/recipes/{id}", (string id, NutriLifeStore store) =>
        {
            var recipe = store.GetRecipe(id);
            return recipe is null ? Results.NotFound(new ApiError("Recipe not found.")) : Results.Ok(recipe);
        });

        endpoints.MapGet("/api/recipes/{id}/nutrition", (string id, int servings, NutriLifeStore store) =>
        {
            if (servings <= 0)
            {
                return Results.BadRequest(new ApiError("Servings must be greater than zero."));
            }

            var nutrition = store.GetRecipeNutrition(id, servings);
            return nutrition is null ? Results.NotFound(new ApiError("Recipe not found.")) : Results.Ok(nutrition);
        });

        endpoints.MapGet("/api/users/{userId}/favorites", (string userId, NutriLifeStore store) =>
            Results.Ok(store.GetFavorites(userId)));

        endpoints.MapPut("/api/users/{userId}/favorites/{recipeId}", (string userId, string recipeId, NutriLifeStore store) =>
            store.SetFavorite(userId, recipeId, favorite: true)
                ? Results.NoContent()
                : Results.NotFound(new ApiError("Recipe not found.")));

        endpoints.MapDelete("/api/users/{userId}/favorites/{recipeId}", (string userId, string recipeId, NutriLifeStore store) =>
            store.SetFavorite(userId, recipeId, favorite: false)
                ? Results.NoContent()
                : Results.NotFound(new ApiError("Recipe not found.")));

        endpoints.MapPut("/api/users/{userId}/daily-target", (string userId, TargetRequest request, NutriLifeStore store) =>
            store.SetDailyTarget(userId, request.Target)
                ? Results.NoContent()
                : Results.BadRequest(new ApiError("Daily target values must not be negative.")));

        endpoints.MapPost("/api/users/{userId}/intake", (string userId, IntakeRequest request, NutriLifeStore store) =>
        {
            if (request.Grams <= 0)
            {
                return Results.BadRequest(new ApiError("Food amount must be greater than zero grams."));
            }

            if (store.GetProduct(request.ProductId) is null)
            {
                return Results.NotFound(new ApiError("Product not found."));
            }

            var intake = store.AddIntake(userId, request);
            return intake is null
                ? Results.BadRequest(new ApiError("User ID or intake data is invalid."))
                : Results.Created($"/api/users/{userId}/intake/{intake.Id}", intake);
        });

        endpoints.MapGet("/api/users/{userId}/remaining-nutrition", (string userId, DateOnly date, NutriLifeStore store) =>
        {
            var remaining = store.GetRemaining(userId, date);
            return remaining is null ? Results.NotFound(new ApiError("Daily target not found.")) : Results.Ok(remaining);
        });

        return endpoints;
    }
}
