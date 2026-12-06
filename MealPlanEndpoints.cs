using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NutriLife.Api;

// US19 - Načrtovanje obrokov
// US36 - Prikaz okvirnih hranilnih vrednosti celotnega načrta obrokov
public static class MealPlanEndpoints
{
    public const string EstimateNote =
        "Hranilne vrednosti načrta so okvirne in temeljijo na vzorčnih podatkih receptov.";

    public static void MapMealPlanEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/meal-plan")
            .WithTags("Meal Plan");

        // Dodajanje recepta v nacrt (dan + obrok)
        group.MapPost("", (
            MealPlanEntryRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            MealPlanService planService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var error = planService.Validate(request);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            var entry = planService.Add(
                user.Id,
                request.Date!.Value,
                request.MealType!.Value,
                request.RecipeId!.Trim(),
                request.Servings ?? 1)!;

            return Results.Created($"/api/meal-plan/{entry.Id}", planService.ToPlannedMeal(entry));
        })
        .WithName("AddMealPlanEntry")
        .WithSummary("Dodajanje recepta v načrt obrokov (US19)");

        // Pregled nacrta (privzeto trenutni teden, ponedeljek-nedelja)
        group.MapGet("", (
            DateOnly? from,
            DateOnly? to,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            MealPlanService planService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var (start, end) = MealPlanService.ResolvePeriod(from, to, today);

            var error = MealPlanService.ValidatePeriod(start, end);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            return Results.Ok(new
            {
                from = start,
                to = end,
                days = planService.GetPlan(user.Id, start, end)
            });
        })
        .WithName("GetMealPlan")
        .WithSummary("Pregled načrta obrokov po dnevih (US19)");

        // Sprememba vnosa v nacrtu
        group.MapPut("/{id:guid}", (
            Guid id,
            MealPlanEntryRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            MealPlanService planService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var error = planService.Validate(request);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            var updated = planService.Update(
                user.Id,
                id,
                request.Date!.Value,
                request.MealType!.Value,
                request.RecipeId!.Trim(),
                request.Servings ?? 1);

            return updated is null
                ? Results.NotFound(new { message = "Vnos v načrtu ne obstaja." })
                : Results.Ok(planService.ToPlannedMeal(updated));
        })
        .WithName("UpdateMealPlanEntry")
        .WithSummary("Sprememba vnosa v načrtu obrokov (US19)");

        // Brisanje vnosa iz nacrta
        group.MapDelete("/{id:guid}", (
            Guid id,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            MealPlanService planService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            return planService.Delete(user.Id, id)
                ? Results.NoContent()
                : Results.NotFound(new { message = "Vnos v načrtu ne obstaja." });
        })
        .WithName("DeleteMealPlanEntry")
        .WithSummary("Brisanje vnosa iz načrta obrokov (US19)");

        // US36: hranilne vrednosti celotnega nacrta
        group.MapGet("/nutrition", (
            DateOnly? from,
            DateOnly? to,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            MealPlanService planService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var (start, end) = MealPlanService.ResolvePeriod(from, to, today);

            var error = MealPlanService.ValidatePeriod(start, end);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            return Results.Ok(new
            {
                nutrition = planService.GetNutrition(user.Id, start, end),
                isEstimate = true,
                note = EstimateNote
            });
        })
        .WithName("GetMealPlanNutrition")
        .WithSummary("Okvirne hranilne vrednosti celotnega načrta obrokov (US36)");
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

// Podatki, ki jih poslje uporabnik
public record MealPlanEntryRequest(
    DateOnly? Date,
    MealType? MealType,
    string? RecipeId,
    int? Servings);

// Shranjen vnos v nacrtu
public record MealPlanEntry(
    Guid Id,
    Guid UserId,
    DateOnly Date,
    MealType MealType,
    string RecipeId,
    string RecipeName,
    int Servings,
    DateTime CreatedAtUtc);

// Vnos z izracunanimi hranili
public record PlannedMeal(
    Guid Id,
    DateOnly Date,
    MealType MealType,
    string RecipeId,
    string RecipeName,
    int Servings,
    Nutrition Nutrition);

// En dan nacrta
public record MealPlanDay(
    DateOnly Date,
    PlannedMeal[] Meals,
    Nutrition Total,
    int? TargetCalories,
    decimal? CalorieDifference);

// US36: povzetek celotnega nacrta
public record MealPlanNutritionResult(
    DateOnly From,
    DateOnly To,
    int PlannedDays,
    int PlannedMeals,
    Nutrition Total,
    Nutrition AveragePerPlannedDay,
    MealPlanDay[] Days);

public sealed class MealPlanService
{
    public const int MaxServings = 20;
    public const int MaxPeriodDays = 31;

    private readonly NutriLifeStore _store;
    private readonly DailyTargetService _targets;

    private readonly ConcurrentDictionary<Guid,
        ConcurrentDictionary<Guid, MealPlanEntry>> _entries = new();

    public MealPlanService(NutriLifeStore store, DailyTargetService targets)
    {
        _store = store;
        _targets = targets;
    }

    public string? Validate(MealPlanEntryRequest request)
    {
        if (request.Date is null)
            return "Manjka datum obroka (npr. 2026-12-07).";

        if (request.MealType is null || !Enum.IsDefined(request.MealType.Value))
            return "Obrok mora biti Breakfast, Lunch, Dinner ali Snack.";

        if (string.IsNullOrWhiteSpace(request.RecipeId))
            return "Manjka recipeId.";

        if (request.Servings is not null && (request.Servings < 1 || request.Servings > MaxServings))
            return $"Število porcij mora biti med 1 in {MaxServings}.";

        if (_store.GetRecipe(request.RecipeId.Trim()) is null)
            return "Recept ne obstaja.";

        return null;
    }

    public static (DateOnly From, DateOnly To) ResolvePeriod(DateOnly? from, DateOnly? to, DateOnly today)
    {
        if (from is null && to is null)
        {
            var offset = ((int)today.DayOfWeek + 6) % 7; // ponedeljek = 0
            var monday = today.AddDays(-offset);
            return (monday, monday.AddDays(6));
        }

        var start = from ?? to!.Value.AddDays(-6);
        var end = to ?? from!.Value.AddDays(6);
        return (start, end);
    }

    public static string? ValidatePeriod(DateOnly from, DateOnly to)
    {
        if (from > to)
            return "Začetni datum mora biti pred končnim.";

        if (to.DayNumber - from.DayNumber + 1 > MaxPeriodDays)
            return $"Načrt lahko prikažeš za največ {MaxPeriodDays} dni.";

        return null;
    }

    public MealPlanEntry? Add(Guid userId, DateOnly date, MealType mealType, string recipeId, int servings)
    {
        var recipe = _store.GetRecipe(recipeId);
        if (recipe is null)
            return null;

        var entry = new MealPlanEntry(
            Guid.NewGuid(),
            userId,
            date,
            mealType,
            recipe.Id,
            recipe.Name,
            servings,
            DateTime.UtcNow);

        _entries
            .GetOrAdd(userId, _ => new ConcurrentDictionary<Guid, MealPlanEntry>())
            [entry.Id] = entry;

        return entry;
    }

    public MealPlanEntry? Update(
        Guid userId,
        Guid id,
        DateOnly date,
        MealType mealType,
        string recipeId,
        int servings)
    {
        if (!_entries.TryGetValue(userId, out var items) ||
            !items.TryGetValue(id, out var existing))
        {
            return null;
        }

        var recipe = _store.GetRecipe(recipeId);
        if (recipe is null)
            return null;

        var updated = existing with
        {
            Date = date,
            MealType = mealType,
            RecipeId = recipe.Id,
            RecipeName = recipe.Name,
            Servings = servings
        };

        items[id] = updated;
        return updated;
    }

    public bool Delete(Guid userId, Guid id)
    {
        return _entries.TryGetValue(userId, out var items)
            && items.TryRemove(id, out _);
    }

    public MealPlanEntry[] GetEntries(Guid userId, DateOnly from, DateOnly to)
    {
        if (!_entries.TryGetValue(userId, out var items))
            return Array.Empty<MealPlanEntry>();

        return items.Values
            .Where(e => e.Date >= from && e.Date <= to)
            .OrderBy(e => e.Date)
            .ThenBy(e => e.MealType)
            .ThenBy(e => e.CreatedAtUtc)
            .ToArray();
    }

    public PlannedMeal ToPlannedMeal(MealPlanEntry entry)
    {
        var nutrition = _store.GetRecipeNutrition(entry.RecipeId, entry.Servings)?.WholeRecipe
            ?? Nutrition.Zero;

        return new PlannedMeal(
            entry.Id,
            entry.Date,
            entry.MealType,
            entry.RecipeId,
            entry.RecipeName,
            entry.Servings,
            RecipeDiscoveryService.RoundNutrition(nutrition));
    }

    public MealPlanDay[] GetPlan(Guid userId, DateOnly from, DateOnly to)
    {
        var entries = GetEntries(userId, from, to);
        var targetCalories = _targets.GetTarget(userId)?.Calories;
        var dayCount = to.DayNumber - from.DayNumber + 1;

        return Enumerable.Range(0, dayCount)
            .Select(i =>
            {
                var date = from.AddDays(i);
                var meals = entries
                    .Where(e => e.Date == date)
                    .Select(ToPlannedMeal)
                    .ToArray();

                var total = RecipeDiscoveryService.RoundNutrition(
                    meals.Aggregate(Nutrition.Zero, (sum, meal) => sum.Add(meal.Nutrition)));

                decimal? difference = meals.Length > 0 && targetCalories is not null
                    ? Math.Round(total.Calories - targetCalories.Value, 1)
                    : null;

                return new MealPlanDay(date, meals, total, targetCalories, difference);
            })
            .ToArray();
    }

    public MealPlanNutritionResult GetNutrition(Guid userId, DateOnly from, DateOnly to)
    {
        var days = GetPlan(userId, from, to);
        var plannedDays = days.Where(d => d.Meals.Length > 0).ToArray();

        var total = RecipeDiscoveryService.RoundNutrition(
            plannedDays.Aggregate(Nutrition.Zero, (sum, day) => sum.Add(day.Total)));

        var average = plannedDays.Length == 0
            ? Nutrition.Zero
            : RecipeDiscoveryService.RoundNutrition(total.Scale(1m / plannedDays.Length));

        return new MealPlanNutritionResult(
            from,
            to,
            plannedDays.Length,
            plannedDays.Sum(d => d.Meals.Length),
            total,
            average,
            days);
    }
}
