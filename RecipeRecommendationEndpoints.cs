
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// US16 - Priporočanje receptov
public static class RecipeRecommendationEndpoints
{
    // Katalog receptov za priporočanje.
    // Kasneje ga lahko razširimo z več recepti.
    private static readonly Recipe[] Recipes =
    {
        new(
            Guid.Parse("10000000-0000-0000-0000-000000000001"),
            "Piščanec z rižem",
            "Piščanec, riž, olivno olje, brokoli",
            new[] { "piščanec", "riž", "olivno olje", "brokoli" },
            new[] { "visokoproteinski", "brez glutena" },
            new[] { "brez glutena" },
            520, 45, 58, 12),

        new(
            Guid.Parse("10000000-0000-0000-0000-000000000002"),
            "Ovsena kaša z banano",
            "Ovseni kosmiči, banana, mleko",
            new[] { "oves", "banana", "mleko" },
            new[] { "vegetarijansko" },
            new[] { "vegetarijansko" },
            380, 14, 62, 9),

        new(
            Guid.Parse("10000000-0000-0000-0000-000000000003"),
            "Losos s krompirjem",
            "Losos, krompir, limona, olivno olje",
            new[] { "losos", "krompir", "limona", "olivno olje" },
            new[] { "visokoproteinski", "brez glutena" },
            new[] { "brez glutena" },
            610, 42, 48, 25),

        new(
            Guid.Parse("10000000-0000-0000-0000-000000000004"),
            "Tofu z zelenjavo",
            "Tofu, paprika, bučke, riž",
            new[] { "tofu", "paprika", "bučke", "riž" },
            new[] { "vegansko", "vegetarijansko", "brez glutena" },
            new[] { "vegansko", "vegetarijansko", "brez glutena" },
            430, 25, 52, 14),

        new(
            Guid.Parse("10000000-0000-0000-0000-000000000005"),
            "Jajčna omleta",
            "Jajca, špinača, olivno olje",
            new[] { "jajca", "špinača", "olivno olje" },
            new[] { "vegetarijansko", "brez glutena" },
            new[] { "vegetarijansko", "brez glutena" },
            320, 24, 5, 22),

        new(
            Guid.Parse("10000000-0000-0000-0000-000000000006"),
            "Lečina enolončnica",
            "Leča, korenje, paradižnik, čebula",
            new[] { "leča", "korenje", "paradižnik", "čebula" },
            new[] { "vegansko", "vegetarijansko", "brez glutena" },
            new[] { "vegansko", "vegetarijansko", "brez glutena" },
            390, 22, 60, 5),

        new(
            Guid.Parse("10000000-0000-0000-0000-000000000007"),
            "Grški jogurt s sadjem",
            "Grški jogurt, jagode, borovnice",
            new[] { "jogurt", "jagode", "borovnice" },
            new[] { "vegetarijansko", "visokoproteinski" },
            new[] { "vegetarijansko" },
            290, 20, 32, 8),

        new(
            Guid.Parse("10000000-0000-0000-0000-000000000008"),
            "Puranje testenine",
            "Puran, testenine, paradižnikova omaka",
            new[] { "puran", "testenine", "paradižnik" },
            new[] { "visokoproteinski" },
            new[] { "visokoproteinski" },
            570, 46, 65, 11)
    };

    public static void MapRecipeRecommendationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/recipes/recommendations")
            .WithTags("Recipe Recommendations");

        // US16 - Priporočanje receptov glede na cilj in omejitve uporabnika
        group.MapGet("", (
            int? take,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            NutritionGoalService goalService,
            DietaryRestrictionsService restrictionsService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            if (take is not null && (take < 1 || take > 20))
                return Results.BadRequest(new
                {
                    message = "Parameter take mora biti med 1 in 20."
                });

            var goal = goalService.GetGoal(user.Id);

            if (goal is null)
                return Results.BadRequest(new
                {
                    message = "Najprej nastavi prehranski cilj na PUT /api/nutrition-goal."
                });

            var restrictions = restrictionsService.Get(user.Id);

            var allergies = restrictions?.Allergies ?? Array.Empty<string>();
            var intolerances = restrictions?.Intolerances ?? Array.Empty<string>();
            var preferences = restrictions?.DietaryPreferences ?? Array.Empty<string>();

            // Najprej izločimo recepte, ki niso skladni z omejitvami.
            var suitableRecipes = Recipes
                .Where(recipe => !HasRestrictionConflict(
                    recipe,
                    allergies,
                    intolerances))
                .Where(recipe => MatchesAllPreferences(recipe, preferences))
                .ToArray();

            // Nato preostale recepte razvrstimo glede na prehranski cilj.
            var recommendations = goal.GoalType switch
            {
                NutritionGoalType.LoseWeight =>
                    suitableRecipes
                        .OrderBy(r => r.Calories)
                        .ThenByDescending(r => r.ProteinG),

                NutritionGoalType.GainMuscle =>
                    suitableRecipes
                        .OrderByDescending(r => r.ProteinG)
                        .ThenByDescending(r => r.Calories),

                NutritionGoalType.MaintainWeight =>
                    suitableRecipes
                        .OrderBy(r => Math.Abs(r.Calories - 500))
                        .ThenByDescending(r => r.ProteinG),

                _ => suitableRecipes.OrderBy(r => r.Name)
            };

            var result = recommendations
                .Take(take ?? 5)
                .Select((recipe, index) => new
                {
                    Rank = index + 1,
                    recipe.Id,
                    recipe.Name,
                    recipe.Description,
                    recipe.Ingredients,
                    recipe.DietaryTags,
                    recipe.Calories,
                    recipe.ProteinG,
                    recipe.CarbsG,
                    recipe.FatG,
                    Reason = GetRecommendationReason(goal.GoalType, recipe)
                })
                .ToArray();

            return Results.Ok(new
            {
                Goal = goal.GoalType.ToString(),
                RestrictionsApplied = new
                {
                    Allergies = allergies,
                    Intolerances = intolerances,
                    DietaryPreferences = preferences
                },
                Count = result.Length,
                Recommendations = result
            });
        })
        .WithName("GetRecipeRecommendations")
        .WithSummary("Priporočanje receptov glede na prehranski cilj in omejitve (US16)");
    }

    // Preveri, ali recept vsebuje sestavino ali alergen,
    // ki ga je uporabnik navedel kot alergijo ali intoleranco.
    private static bool HasRestrictionConflict(
        Recipe recipe,
        IEnumerable<string> allergies,
        IEnumerable<string> intolerances)
    {
        var restrictedItems = allergies.Concat(intolerances);

        return restrictedItems.Any(restriction =>
            !string.IsNullOrWhiteSpace(restriction) &&
            (
                recipe.Ingredients.Any(x => ContainsTerm(x, restriction)) ||
                recipe.Allergens.Any(x => ContainsTerm(x, restriction))
            ));
    }

    // Vsaka shranjena prehranska preferenca mora biti izpolnjena.
    private static bool MatchesAllPreferences(
        Recipe recipe,
        IEnumerable<string> preferences)
    {
        return preferences.All(preference =>
        {
            var value = Normalize(preference);

            if (string.IsNullOrWhiteSpace(value))
                return true;

            if (value.Contains("vegansko") || value.Contains("vegan"))
                return recipe.DietaryTags.Contains("vegansko");

            if (value.Contains("vegetarijansko") || value.Contains("vegetarian"))
                return recipe.DietaryTags.Contains("vegetarijansko");

            if (value.Contains("brez glutena") || value.Contains("gluten-free"))
                return recipe.DietaryTags.Contains("brez glutena");

            if (value.Contains("visokoproteinski") || value.Contains("high protein"))
                return recipe.DietaryTags.Contains("visokoproteinski");

            // Za druge preference preverimo oznake recepta.
            return recipe.DietaryTags.Any(tag =>
                ContainsTerm(tag, preference));
        });
    }

    private static bool ContainsTerm(string text, string term)
    {
        return Normalize(text).Contains(Normalize(term));
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        return value.Trim().ToLowerInvariant();
    }

    private static string GetRecommendationReason(
        NutritionGoalType goal,
        Recipe recipe)
    {
        return goal switch
        {
            NutritionGoalType.LoseWeight =>
                "Razvrščeno glede na nižjo energijsko vrednost in vsebnost beljakovin.",

            NutritionGoalType.GainMuscle =>
                "Razvrščeno glede na višjo vsebnost beljakovin.",

            NutritionGoalType.MaintainWeight =>
                "Razvrščeno glede na uravnoteženo energijsko vrednost.",

            _ => "Recept ustreza izbranim prehranskim omejitvam."
        };
    }

    private static UserAccount? GetUser(
        string? authorization,
        AuthService authService)
    {
        if (string.IsNullOrWhiteSpace(authorization) ||
            !authorization.StartsWith(
                "Bearer ",
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = authorization["Bearer ".Length..].Trim();
        return authService.GetUserByToken(token);
    }
}

// Podatkovni model recepta za US16
public record Recipe(
    Guid Id,
    string Name,
    string Description,
    string[] Ingredients,
    string[] Allergens,
    string[] DietaryTags,
    double Calories,
    double ProteinG,
    double CarbsG,
    double FatG);
