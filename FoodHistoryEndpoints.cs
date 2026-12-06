using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// US12 - Pregled preteklih dni in zaužite hrane
public static class FoodHistoryEndpoints
{
    public static void MapFoodHistoryEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/food-log/history")
            .WithTags("Food Log");

        // Neobvezni parametri: from, to (privzeto zadnjih 7 dni),
        // includeEntries (privzeto false), newestFirst (privzeto true)
        group.MapGet("", (
            DateOnly? from,
            DateOnly? to,
            bool? includeEntries,
            bool? newestFirst,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            FoodHistoryService historyService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var (start, end) = FoodHistoryService.ResolvePeriod(from, to, today);

            var error = FoodHistoryService.ValidatePeriod(start, end);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            return Results.Ok(historyService.GetHistory(
                user.Id,
                start,
                end,
                includeEntries ?? false,
                newestFirst ?? true));
        })
        .WithName("GetFoodHistory")
        .WithSummary("Pregled preteklih dni in zaužite hrane (US12)");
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

// En dan v zgodovini prehrane
public record FoodHistoryDay(
    DateOnly Date,
    int EntryCount,
    double TotalCalories,
    double TotalProteinG,
    double TotalCarbsG,
    double TotalFatG,
    int? TargetCalories,
    double? CalorieDifference,
    bool? WithinTarget,
    FoodLogEntry[]? Entries);

// Zgodovina za izbrano obdobje
public record FoodHistoryResult(
    DateOnly From,
    DateOnly To,
    int DaysWithEntries,
    double TotalCalories,
    double AverageCaloriesPerLoggedDay,
    int? DaysWithinTarget,
    FoodHistoryDay[] Days);

// Pregled preteklih dni. Podatke bere iz FoodLogService (US08/US09)
// in jih primerja z dnevnimi cilji iz DailyTargetService (US05).
public sealed class FoodHistoryService
{
    public const int DefaultPeriodDays = 7;
    public const int MaxPeriodDays = 366;

    // Dan je "v okviru cilja", ce odstopa najvec za 10 %
    public const double TargetTolerancePercent = 10;

    private readonly FoodLogService _log;
    private readonly DailyTargetService _targets;

    public FoodHistoryService(FoodLogService log, DailyTargetService targets)
    {
        _log = log;
        _targets = targets;
    }

    public static (DateOnly From, DateOnly To) ResolvePeriod(DateOnly? from, DateOnly? to, DateOnly today)
    {
        var end = to ?? (from is null ? today : from.Value.AddDays(DefaultPeriodDays - 1));
        var start = from ?? end.AddDays(-(DefaultPeriodDays - 1));
        return (start, end);
    }

    public static string? ValidatePeriod(DateOnly from, DateOnly to)
    {
        if (from > to)
            return "Začetni datum mora biti pred končnim.";

        if (to.DayNumber - from.DayNumber + 1 > MaxPeriodDays)
            return $"Obdobje je lahko dolgo največ {MaxPeriodDays} dni.";

        return null;
    }

    public FoodHistoryResult GetHistory(
        Guid userId,
        DateOnly from,
        DateOnly to,
        bool includeEntries,
        bool newestFirst = true)
    {
        var target = _targets.GetTarget(userId);

        var byDate = _log.GetEntries(userId)
            .Where(e => e.Date >= from && e.Date <= to)
            .GroupBy(e => e.Date)
            .ToDictionary(g => g.Key, g => g.ToArray());

        var days = new List<FoodHistoryDay>();
        var dayCount = to.DayNumber - from.DayNumber + 1;

        for (var i = 0; i < dayCount; i++)
        {
            var date = from.AddDays(i);
            var entries = byDate.TryGetValue(date, out var list) ? list : Array.Empty<FoodLogEntry>();
            var calories = Math.Round(entries.Sum(e => e.Calories), 1);

            double? difference = target is null || entries.Length == 0
                ? null
                : Math.Round(calories - target.Calories, 1);

            bool? withinTarget = difference is null
                ? null
                : Math.Abs(difference.Value) <= target!.Calories * TargetTolerancePercent / 100.0;

            days.Add(new FoodHistoryDay(
                date,
                entries.Length,
                calories,
                Math.Round(entries.Sum(e => e.ProteinG), 1),
                Math.Round(entries.Sum(e => e.CarbsG), 1),
                Math.Round(entries.Sum(e => e.FatG), 1),
                target?.Calories,
                difference,
                withinTarget,
                includeEntries ? entries : null));
        }

        if (newestFirst)
            days.Reverse();

        var loggedDays = days.Where(d => d.EntryCount > 0).ToArray();
        var totalCalories = Math.Round(loggedDays.Sum(d => d.TotalCalories), 1);

        return new FoodHistoryResult(
            from,
            to,
            loggedDays.Length,
            totalCalories,
            loggedDays.Length == 0 ? 0 : Math.Round(totalCalories / loggedDays.Length, 1),
            target is null ? null : loggedDays.Count(d => d.WithinTarget == true),
            days.ToArray());
    }
}
