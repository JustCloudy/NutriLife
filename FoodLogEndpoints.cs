using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// US08, US09, US10 - Ročni vnos živil, prehranski dnevnik in dnevni seštevek hranil
public static class FoodLogEndpoints
{
    public static void MapFoodLogEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/food-log")
            .WithTags("Food Log");

        // Ročni vnos živila in količine (v gramih) - US08
        group.MapPost("", (
            FoodLogEntryRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            FoodService foodService,
            FoodLogService logService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var error = Validate(request, foodService);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            string foodName;
            double kcalPer100g;
            double proteinPer100g;
            double carbsPer100g;
            double fatPer100g;
            Guid? foodId = request.FoodId;

            if (request.FoodId is not null)
            {
                var food = foodService.GetById(request.FoodId.Value)!;
                foodName = food.Name;
                kcalPer100g = food.CaloriesPer100g;
                proteinPer100g = food.ProteinGPer100g;
                carbsPer100g = food.CarbsGPer100g;
                fatPer100g = food.FatGPer100g;
            }
            else
            {
                foodName = request.FoodName!.Trim();
                kcalPer100g = request.CaloriesPer100g!.Value;
                proteinPer100g = request.ProteinGPer100g!.Value;
                carbsPer100g = request.CarbsGPer100g!.Value;
                fatPer100g = request.FatGPer100g!.Value;

                if (request.SaveToCatalog)
                {
                    var createdFood = foodService.Add(
                        foodName,
                        request.Category ?? "Po meri",
                        kcalPer100g,
                        proteinPer100g,
                        carbsPer100g,
                        fatPer100g);
                    foodId = createdFood.Id;
                }
            }

            var date = request.Date ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var mealType = request.MealType ?? MealType.Snack;

            var entry = logService.AddEntry(
                user.Id,
                foodId,
                foodName,
                request.QuantityGrams!.Value,
                date,
                mealType,
                kcalPer100g,
                proteinPer100g,
                carbsPer100g,
                fatPer100g);

            return Results.Created($"/api/food-log/{entry.Id}", ToResponse(entry));
        })
        .WithName("AddFoodLogEntry")
        .WithSummary("Ročni vnos živila in količine v gramih (US08)");

        // Pregled vnosov za določen dan (ali vseh vnosov)
        group.MapGet("", (
            DateOnly? date,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            FoodLogService logService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var entries = logService.GetEntries(user.Id, date);

            return Results.Ok(new
            {
                date,
                count = entries.Length,
                entries = entries.Select(ToResponse).ToArray()
            });
        })
        .WithName("GetFoodLogEntries")
        .WithSummary("Pregled vnesenih živil");

        // Prehranski dnevnik razdeljen po obrokih za izbrani dan - US09
        group.MapGet("/diary", (
            DateOnly? date,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            FoodLogService logService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var diary = logService.GetDiaryByDate(user.Id, targetDate);

            return Results.Ok(new
            {
                diary.Date,
                diary.TotalCalories,
                diary.TotalProteinG,
                diary.TotalCarbsG,
                diary.TotalFatG,
                meals = diary.Meals.Select(m => new
                {
                    m.MealType,
                    m.Calories,
                    m.ProteinG,
                    m.CarbsG,
                    m.FatG,
                    entries = m.Entries.Select(ToResponse).ToArray()
                }).ToArray()
            });
        })
        .WithName("GetFoodDiary")
        .WithSummary("Prehranski dnevnik po obrokih za izbrani dan (US09)");

        // Dnevni seštevek hranil in primerjava s cilji - US10
        group.MapGet("/summary", (
            DateOnly? date,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            FoodLogService logService,
            DailyTargetService targetService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var summary = logService.GetDailySummary(user.Id, targetDate);
            var target = targetService.GetTarget(user.Id);

            object? comparison = target is null
                ? null
                : new
                {
                    target.Calories,
                    target.ProteinG,
                    target.CarbsG,
                    target.FatG,
                    remainingCalories = Math.Round(target.Calories - summary.TotalCalories, 1),
                    remainingProteinG = Math.Round(target.ProteinG - summary.TotalProteinG, 1),
                    remainingCarbsG = Math.Round(target.CarbsG - summary.TotalCarbsG, 1),
                    remainingFatG = Math.Round(target.FatG - summary.TotalFatG, 1)
                };

            return Results.Ok(new
            {
                summary.Date,
                summary.EntryCount,
                summary.TotalCalories,
                summary.TotalProteinG,
                summary.TotalCarbsG,
                summary.TotalFatG,
                targets = comparison
            });
        })
        .WithName("GetDailyNutritionSummary")
        .WithSummary("Dnevni seštevek hranil za izbrani dan (US10)");

        // Brisanje posameznega vnosa
        group.MapDelete("/{id:guid}", (
            Guid id,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            FoodLogService logService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            return logService.DeleteEntry(user.Id, id)
                ? Results.NoContent()
                : Results.NotFound(new { message = "Vnos živila ni bil najden." });
        })
        .WithName("DeleteFoodLogEntry")
        .WithSummary("Brisanje vnosa živila");
    }

    public static string? Validate(FoodLogEntryRequest request, FoodService foodService)
    {
        if (request.QuantityGrams is null || request.QuantityGrams <= 0 || request.QuantityGrams > 10000)
            return "Količina živila mora biti med 1 in 10000 g.";

        if (request.MealType is not null && !Enum.IsDefined(request.MealType.Value))
            return "Obrok mora biti Breakfast, Lunch, Dinner ali Snack.";

        if (request.FoodId is not null)
        {
            if (foodService.GetById(request.FoodId.Value) is null)
                return "Izbrano živilo (foodId) ne obstaja v katalogu.";

            return null;
        }

        if (string.IsNullOrWhiteSpace(request.FoodName) || request.FoodName.Trim().Length < 2)
            return "Vnesi foodId iz kataloga ali pa ime živila (foodName, vsaj 2 znaka).";

        if (request.CaloriesPer100g is null || request.CaloriesPer100g < 0 || request.CaloriesPer100g > 1000)
            return "Kalorije na 100 g morajo biti med 0 in 1000.";

        if (request.ProteinGPer100g is null || request.ProteinGPer100g < 0 || request.ProteinGPer100g > 100)
            return "Beljakovine na 100 g morajo biti med 0 in 100 g.";

        if (request.CarbsGPer100g is null || request.CarbsGPer100g < 0 || request.CarbsGPer100g > 100)
            return "Ogljikovi hidrati na 100 g morajo biti med 0 in 100 g.";

        if (request.FatGPer100g is null || request.FatGPer100g < 0 || request.FatGPer100g > 100)
            return "Maščobe na 100 g morajo biti med 0 in 100 g.";

        return null;
    }

    private static object ToResponse(FoodLogEntry entry) => new
    {
        entry.Id,
        entry.FoodId,
        entry.FoodName,
        entry.QuantityGrams,
        entry.Date,
        entry.MealType,
        entry.Calories,
        entry.ProteinG,
        entry.CarbsG,
        entry.FatG,
        entry.CreatedAtUtc
    };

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

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MealType
{
    Breakfast,
    Lunch,
    Dinner,
    Snack
}

public record FoodLogEntryRequest(
    Guid? FoodId,
    string? FoodName,
    string? Category,
    double? QuantityGrams,
    DateOnly? Date,
    MealType? MealType,
    double? CaloriesPer100g,
    double? ProteinGPer100g,
    double? CarbsGPer100g,
    double? FatGPer100g,
    bool SaveToCatalog = false);

public record FoodLogEntry(
    Guid Id,
    Guid UserId,
    Guid? FoodId,
    string FoodName,
    double QuantityGrams,
    DateOnly Date,
    MealType MealType,
    double Calories,
    double ProteinG,
    double CarbsG,
    double FatG,
    DateTime CreatedAtUtc);

public record MealGroupSummary(
    MealType MealType,
    double Calories,
    double ProteinG,
    double CarbsG,
    double FatG,
    FoodLogEntry[] Entries);

public record DailyFoodDiary(
    DateOnly Date,
    double TotalCalories,
    double TotalProteinG,
    double TotalCarbsG,
    double TotalFatG,
    MealGroupSummary[] Meals);

public record DailyNutritionSummary(
    DateOnly Date,
    int EntryCount,
    double TotalCalories,
    double TotalProteinG,
    double TotalCarbsG,
    double TotalFatG);

public sealed class FoodLogService
{
    private readonly ConcurrentDictionary<Guid, List<FoodLogEntry>> _entriesByUser = new();

    public FoodLogEntry AddEntry(
        Guid userId,
        Guid? foodId,
        string foodName,
        double quantityGrams,
        DateOnly date,
        MealType mealType,
        double caloriesPer100g,
        double proteinGPer100g,
        double carbsGPer100g,
        double fatGPer100g)
    {
        var factor = quantityGrams / 100.0;

        var entry = new FoodLogEntry(
            Guid.NewGuid(),
            userId,
            foodId,
            foodName.Trim(),
            Math.Round(quantityGrams, 1),
            date,
            mealType,
            Math.Round(caloriesPer100g * factor, 1),
            Math.Round(proteinGPer100g * factor, 1),
            Math.Round(carbsGPer100g * factor, 1),
            Math.Round(fatGPer100g * factor, 1),
            DateTime.UtcNow);

        var list = _entriesByUser.GetOrAdd(userId, _ => new List<FoodLogEntry>());
        lock (list)
        {
            list.Add(entry);
        }

        return entry;
    }

    public FoodLogEntry[] GetEntries(Guid userId, DateOnly? date = null)
    {
        if (!_entriesByUser.TryGetValue(userId, out var list))
            return Array.Empty<FoodLogEntry>();

        lock (list)
        {
            return list
                .Where(e => date is null || e.Date == date.Value)
                .OrderBy(e => e.Date)
                .ThenBy(e => e.CreatedAtUtc)
                .ToArray();
        }
    }

    public DailyFoodDiary GetDiaryByDate(Guid userId, DateOnly date)
    {
        var entries = GetEntries(userId, date);

        var meals = Enum.GetValues<MealType>()
            .Select(mealType =>
            {
                var mealEntries = entries.Where(e => e.MealType == mealType).ToArray();
                return new MealGroupSummary(
                    mealType,
                    Math.Round(mealEntries.Sum(e => e.Calories), 1),
                    Math.Round(mealEntries.Sum(e => e.ProteinG), 1),
                    Math.Round(mealEntries.Sum(e => e.CarbsG), 1),
                    Math.Round(mealEntries.Sum(e => e.FatG), 1),
                    mealEntries);
            })
            .ToArray();

        return new DailyFoodDiary(
            date,
            Math.Round(entries.Sum(e => e.Calories), 1),
            Math.Round(entries.Sum(e => e.ProteinG), 1),
            Math.Round(entries.Sum(e => e.CarbsG), 1),
            Math.Round(entries.Sum(e => e.FatG), 1),
            meals);
    }

    public DailyNutritionSummary GetDailySummary(Guid userId, DateOnly date)
    {
        var entries = GetEntries(userId, date);

        return new DailyNutritionSummary(
            date,
            entries.Length,
            Math.Round(entries.Sum(e => e.Calories), 1),
            Math.Round(entries.Sum(e => e.ProteinG), 1),
            Math.Round(entries.Sum(e => e.CarbsG), 1),
            Math.Round(entries.Sum(e => e.FatG), 1));
    }

    public bool DeleteEntry(Guid userId, Guid entryId)
    {
        if (!_entriesByUser.TryGetValue(userId, out var list))
            return false;

        lock (list)
        {
            var index = list.FindIndex(e => e.Id == entryId);
            if (index < 0)
                return false;

            list.RemoveAt(index);
            return true;
        }
    }
}
