using System;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// US25 - Razmerje zaužitih in porabljenih kalorij
public static class EnergyBalanceEndpoints
{
    public const string EstimateNote =
        "Porabljene kalorije so le približna ocena. Dejanska vrednost je odvisna od telesnih značilnosti in intenzivnosti aktivnosti.";

    public static void MapEnergyBalanceEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/energy-balance")
            .WithTags("Energy Balance");

        // Razmerje za en dan
        group.MapGet("/{date}", (
            DateOnly date,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            EnergyBalanceService balanceService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            return Results.Ok(new
            {
                day = balanceService.GetDay(user.Id, date),
                isEstimate = true,
                note = EstimateNote
            });
        })
        .WithName("GetDailyEnergyBalance")
        .WithSummary("Zaužite in porabljene kalorije za izbrani dan (US25)");

        // Razmerje za obdobje (privzeto zadnjih 7 dni)
        group.MapGet("", (
            DateOnly? from,
            DateOnly? to,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            EnergyBalanceService balanceService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var (start, end) = FoodHistoryService.ResolvePeriod(from, to, today);

            var error = FoodHistoryService.ValidatePeriod(start, end);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            return Results.Ok(new
            {
                balance = balanceService.GetPeriod(user.Id, start, end),
                isEstimate = true,
                note = EstimateNote
            });
        })
        .WithName("GetEnergyBalanceHistory")
        .WithSummary("Razmerje zaužitih in porabljenih kalorij za obdobje (US25)");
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

// Razmerje za en dan
public record EnergyBalanceDay(
    DateOnly Date,
    double ConsumedCalories,
    double BurnedCalories,
    double NetCalories,
    double? ConsumedToBurnedRatio,
    int? TargetCalories,
    double? RemainingCalories,
    string Status);

// Razmerje za obdobje
public record EnergyBalanceResult(
    DateOnly From,
    DateOnly To,
    double TotalConsumed,
    double TotalBurned,
    double TotalNet,
    double AverageNetPerDay,
    EnergyBalanceDay[] Days);

// Zdruzi prehranski dnevnik (US08-US10) in aktivnosti (US22/US23)
public sealed class EnergyBalanceService
{
    private readonly FoodLogService _food;
    private readonly ActivityLogService _activity;
    private readonly DailyTargetService _targets;

    public EnergyBalanceService(
        FoodLogService food,
        ActivityLogService activity,
        DailyTargetService targets)
    {
        _food = food;
        _activity = activity;
        _targets = targets;
    }

    public EnergyBalanceDay GetDay(Guid userId, DateOnly date)
    {
        var consumed = _food.GetDailySummary(userId, date).TotalCalories;
        var burned = Math.Round(_activity.GetDaySummary(userId, date).TotalCaloriesBurned, 1);
        var net = Math.Round(consumed - burned, 1);
        var target = _targets.GetTarget(userId);

        double? ratio = burned > 0 ? Math.Round(consumed / burned, 2) : null;

        // Dnevni "proracun": cilj + porabljeno z aktivnostjo - zauzito
        double? remaining = target is null
            ? null
            : Math.Round(target.Calories + burned - consumed, 1);

        return new EnergyBalanceDay(
            date,
            consumed,
            burned,
            net,
            ratio,
            target?.Calories,
            remaining,
            DescribeStatus(consumed, burned, net, remaining));
    }

    public EnergyBalanceResult GetPeriod(Guid userId, DateOnly from, DateOnly to)
    {
        var dayCount = to.DayNumber - from.DayNumber + 1;
        var days = Enumerable.Range(0, dayCount)
            .Select(i => GetDay(userId, from.AddDays(i)))
            .ToArray();

        var totalConsumed = Math.Round(days.Sum(d => d.ConsumedCalories), 1);
        var totalBurned = Math.Round(days.Sum(d => d.BurnedCalories), 1);
        var totalNet = Math.Round(totalConsumed - totalBurned, 1);

        return new EnergyBalanceResult(
            from,
            to,
            totalConsumed,
            totalBurned,
            totalNet,
            dayCount == 0 ? 0 : Math.Round(totalNet / dayCount, 1),
            days);
    }

    public static string DescribeStatus(double consumed, double burned, double net, double? remaining)
    {
        if (consumed == 0 && burned == 0)
            return "Ni podatkov";

        if (remaining is not null)
            return remaining.Value >= 0 ? "Pod dnevnim ciljem" : "Nad dnevnim ciljem";

        if (net > 0)
            return "Presežek kalorij";

        return net < 0 ? "Primanjkljaj kalorij" : "Ravnovesje";
    }
}
