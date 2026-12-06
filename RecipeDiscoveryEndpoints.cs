using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NutriLife.Api;

// US16 - Priporočanje receptov glede na cilj uporabnika
// US18 - Sestavine doma in primerni recepti
// Recepti in izdelki se berejo iz NutriLifeStore (US13-US15, US30).
public static class RecipeDiscoveryEndpoints
{
    public static void MapRecipeDiscoveryEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/recipes")
            .WithTags("Recipe Discovery");

        // US16: cilj se vzame iz /api/nutrition-goal, omejitve iz /api/dietary-restrictions.
        // Parameter goal je neobvezen in povozi shranjeni cilj.
        group.MapGet("/recommended", (
            NutritionGoalType? goal,
            int? limit,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            NutritionGoalService goalService,
            DietaryRestrictionsService restrictionsService,
            DailyTargetService targetService,
            RecipeDiscoveryService discoveryService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            if (goal is not null && !Enum.IsDefined(goal.Value))
                return Results.BadRequest(new { message = "Cilj mora biti LoseWeight, MaintainWeight ali GainMuscle." });

            var take = limit ?? 5;
            if (take < 1 || take > 50)
                return Results.BadRequest(new { message = "Limit mora biti med 1 in 50." });

            var storedGoal = goalService.GetGoal(user.Id)?.GoalType;
            var effectiveGoal = goal ?? storedGoal ?? NutritionGoalType.MaintainWeight;
            var goalSource = goal is not null ? "query" : storedGoal is not null ? "saved" : "default";

            var result = discoveryService.Recommend(
                effectiveGoal,
                restrictionsService.Get(user.Id),
                targetService.GetTarget(user.Id)?.Calories,
                take);

            return Results.Ok(new
            {
                goal = effectiveGoal,
                goalSource,
                result.IgnoredPreferences,
                recommendations = result.Recommendations
            });
        })
        .WithName("GetRecommendedRecipes")
        .WithSummary("Priporočeni recepti glede na cilj in omejitve (US16)");

        // US18: uporabnik poslje sestavine, ki jih ima doma.
        // Prijava ni obvezna; ce je uporabnik prijavljen, se upostevajo njegove omejitve.
        group.MapPost("/by-ingredients", (
            PantryRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            DietaryRestrictionsService restrictionsService,
            RecipeDiscoveryService discoveryService) =>
        {
            var error = RecipeDiscoveryService.ValidatePantry(request);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            UserDietaryRestrictions? restrictions = null;
            if (request.RespectRestrictions)
            {
                var user = GetUser(authorization, authService);
                if (user is not null)
                    restrictions = restrictionsService.Get(user.Id);
            }

            return Results.Ok(discoveryService.FindByIngredients(
                request.Ingredients!,
                request.MaxMissing,
                restrictions));
        })
        .WithName("FindRecipesByIngredients")
        .WithSummary("Recepti iz sestavin, ki jih imaš doma (US18)");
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

public record RecipeRecommendation(
    string RecipeId,
    string Name,
    string Description,
    IReadOnlyList<string> Tags,
    Nutrition PerServing,
    double Score,
    string Reason,
    double? PercentOfDailyCalories);

public record RecipeRecommendationResult(
    RecipeRecommendation[] Recommendations,
    string[] IgnoredPreferences);

public record PantryRequest(
    string[]? Ingredients,
    int? MaxMissing,
    bool RespectRestrictions = true);

public record IngredientNeed(
    string ProductId,
    string Name,
    decimal Amount,
    string Unit);

public record RecipePantryMatch(
    string RecipeId,
    string Name,
    int MatchedCount,
    int TotalCount,
    double CoveragePercent,
    bool CanCookNow,
    IngredientNeed[] Have,
    IngredientNeed[] Missing);

public record PantryResult(
    RecipePantryMatch[] Recipes,
    string[] UnrecognizedIngredients);

public sealed class RecipeDiscoveryService
{
    public const int MaxPantryItems = 50;

    // Prehranske zelje (US06) -> oznake receptov
    private static readonly Dictionary<string, string> PreferenceTags = new(StringComparer.OrdinalIgnoreCase)
    {
        ["vegetarian"] = "vegetarian",
        ["vegetarijansko"] = "vegetarian",
        ["vegetarijanska"] = "vegetarian",
        ["vegetarijanec"] = "vegetarian",
        ["vegan"] = "vegan",
        ["vegansko"] = "vegan",
        ["veganska"] = "vegan",
        ["gluten-free"] = "gluten-free",
        ["brez glutena"] = "gluten-free",
        ["high-protein"] = "high-protein",
        ["visoko beljakovinsko"] = "high-protein"
    };

    // Alergije / intolerance (US06) -> oznaka izdelka
    private static readonly Dictionary<string, string> AllergenTags = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mleko"] = "contains-dairy",
        ["laktoza"] = "contains-dairy",
        ["mlečni izdelki"] = "contains-dairy",
        ["dairy"] = "contains-dairy",
        ["lactose"] = "contains-dairy",
        ["milk"] = "contains-dairy"
    };

    private static readonly HashSet<string> GlutenTerms = new(StringComparer.OrdinalIgnoreCase)
    {
        "gluten", "celiakija", "pšenica", "wheat"
    };

    private readonly NutriLifeStore _store;

    public RecipeDiscoveryService(NutriLifeStore store)
    {
        _store = store;
    }

    // ---- US16 ----

    public RecipeRecommendationResult Recommend(
        NutritionGoalType goal,
        UserDietaryRestrictions? restrictions,
        int? dailyCalories,
        int limit)
    {
        var (requiredTags, ignored) = ResolvePreferences(restrictions);
        var avoid = GetAvoidTerms(restrictions);

        var recommendations = _store.GetRecipes(null, null, null)
            .Where(recipe => IsAllowed(recipe, requiredTags, avoid))
            .Select(recipe => BuildRecommendation(recipe, goal, dailyCalories))
            .OfType<RecipeRecommendation>()
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToArray();

        return new RecipeRecommendationResult(recommendations, ignored);
    }

    private RecipeRecommendation? BuildRecommendation(Recipe recipe, NutritionGoalType goal, int? dailyCalories)
    {
        var perServing = _store.GetRecipeNutrition(recipe.Id, 1)?.PerServing;
        if (perServing is null)
            return null;

        var calories = (double)perServing.Calories;
        var protein = (double)perServing.ProteinGrams;

        double score;
        string reason;

        switch (goal)
        {
            case NutritionGoalType.LoseWeight:
                score = -calories;
                reason = $"Manj kalorij na porcijo ({Math.Round(calories)} kcal).";
                break;
            case NutritionGoalType.GainMuscle:
                score = protein;
                reason = $"Veliko beljakovin na porcijo ({Math.Round(protein, 1)} g).";
                break;
            default:
                // Uravnotezeno: delez kalorij iz beljakovin cim blizje 25 %
                var proteinShare = calories > 0 ? protein * 4 / calories : 0;
                score = -Math.Abs(proteinShare - 0.25);
                reason = $"Uravnoteženo razmerje hranil ({Math.Round(proteinShare * 100)} % kalorij iz beljakovin).";
                break;
        }

        double? percentOfDaily = dailyCalories is > 0
            ? Math.Round(calories / dailyCalories.Value * 100, 1)
            : null;

        return new RecipeRecommendation(
            recipe.Id,
            recipe.Name,
            recipe.Description,
            recipe.Tags,
            RoundNutrition(perServing),
            Math.Round(score, 3),
            reason,
            percentOfDaily);
    }

    // ---- US18 ----

    public static string? ValidatePantry(PantryRequest request)
    {
        if (request.Ingredients is null || request.Ingredients.Length == 0)
            return "Vnesi vsaj eno sestavino, ki jo imaš doma.";

        if (request.Ingredients.Length > MaxPantryItems)
            return $"Vneseš lahko največ {MaxPantryItems} sestavin.";

        if (request.Ingredients.Any(i => string.IsNullOrWhiteSpace(i) || i.Trim().Length < 2))
            return "Vsaka sestavina mora imeti vsaj 2 znaka.";

        if (request.MaxMissing is < 0)
            return "maxMissing ne sme biti negativen.";

        return null;
    }

    public PantryResult FindByIngredients(
        IEnumerable<string> ingredients,
        int? maxMissing,
        UserDietaryRestrictions? restrictions)
    {
        var terms = ingredients
            .Select(i => i.Trim())
            .Where(i => i.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var products = _store.GetProducts();
        var unrecognized = terms
            .Where(term => !products.Any(product => Matches(product, term)))
            .ToArray();

        var (requiredTags, _) = ResolvePreferences(restrictions);
        var avoid = GetAvoidTerms(restrictions);

        var matches = new List<RecipePantryMatch>();

        foreach (var recipe in _store.GetRecipes(null, null, null))
        {
            if (!IsAllowed(recipe, requiredTags, avoid))
                continue;

            var have = new List<IngredientNeed>();
            var missing = new List<IngredientNeed>();

            foreach (var ingredient in recipe.Ingredients)
            {
                var product = _store.GetProduct(ingredient.ProductId);
                var need = new IngredientNeed(
                    ingredient.ProductId,
                    product?.Name ?? ingredient.ProductId,
                    ingredient.Grams,
                    product?.Unit ?? "g");

                if (product is not null && terms.Any(term => Matches(product, term)))
                    have.Add(need);
                else
                    missing.Add(need);
            }

            if (have.Count == 0)
                continue;

            if (maxMissing is not null && missing.Count > maxMissing.Value)
                continue;

            var total = recipe.Ingredients.Count;

            matches.Add(new RecipePantryMatch(
                recipe.Id,
                recipe.Name,
                have.Count,
                total,
                Math.Round(have.Count * 100.0 / total, 1),
                missing.Count == 0,
                have.ToArray(),
                missing.ToArray()));
        }

        return new PantryResult(
            matches
                .OrderBy(m => m.Missing.Length)
                .ThenByDescending(m => m.CoveragePercent)
                .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            unrecognized);
    }

    // ---- Skupna logika za omejitve ----

    public static (string[] RequiredTags, string[] Ignored) ResolvePreferences(UserDietaryRestrictions? restrictions)
    {
        if (restrictions is null)
            return (Array.Empty<string>(), Array.Empty<string>());

        var required = new List<string>();
        var ignored = new List<string>();

        foreach (var preference in restrictions.DietaryPreferences)
        {
            if (PreferenceTags.TryGetValue(preference.Trim(), out var tag))
                required.Add(tag);
            else
                ignored.Add(preference);
        }

        return (required.Distinct().ToArray(), ignored.ToArray());
    }

    public bool IsAllowed(Recipe recipe, IReadOnlyCollection<string> requiredTags, IReadOnlyCollection<string> avoid)
    {
        if (requiredTags.Any(tag => !recipe.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase)))
            return false;

        return !avoid.Any(term => ContainsAllergen(recipe, term));
    }

    private bool ContainsAllergen(Recipe recipe, string term)
    {
        var cleanTerm = term.Trim();
        if (cleanTerm.Length == 0)
            return false;

        // Pri glutenu dovolimo le recepte z oznako gluten-free
        if (GlutenTerms.Contains(cleanTerm))
            return !recipe.Tags.Contains("gluten-free", StringComparer.OrdinalIgnoreCase);

        var tag = AllergenTags.TryGetValue(cleanTerm, out var mapped)
            ? mapped
            : "contains-" + cleanTerm.ToLowerInvariant();

        if (recipe.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
            return true;

        foreach (var ingredient in recipe.Ingredients)
        {
            var product = _store.GetProduct(ingredient.ProductId);
            if (product is null)
                continue;

            if (product.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase) ||
                product.Name.Contains(cleanTerm, StringComparison.OrdinalIgnoreCase) ||
                product.Id.Equals(cleanTerm, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string[] GetAvoidTerms(UserDietaryRestrictions? restrictions)
    {
        return restrictions is null
            ? Array.Empty<string>()
            : restrictions.Allergies.Concat(restrictions.Intolerances).ToArray();
    }

    public static bool Matches(Product product, string term)
    {
        return product.Id.Equals(term, StringComparison.OrdinalIgnoreCase) ||
               product.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
               term.Contains(product.Name, StringComparison.OrdinalIgnoreCase);
    }

    public static Nutrition RoundNutrition(Nutrition nutrition) => new(
        Math.Round(nutrition.Calories, 1),
        Math.Round(nutrition.ProteinGrams, 1),
        Math.Round(nutrition.CarbohydrateGrams, 1),
        Math.Round(nutrition.FatGrams, 1));
}
