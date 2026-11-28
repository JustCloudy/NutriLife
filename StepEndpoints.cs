using System;
using System.Collections.Concurrent;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// Cilj korakov in napredek (koraki se belezijo v ActivityLogEndpoints)
public static class StepEndpoints
{
    public static void MapStepEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/steps")
            .WithTags("Steps");

        // Nastavitev dnevnega cilja korakov
        group.MapPut("/goal", (
            StepGoalRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            StepService stepService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            if (request.DailyGoal < 1 || request.DailyGoal > 100000)
                return Results.BadRequest(new
                {
                    message = "Dnevni cilj korakov mora biti med 1 in 100000."
                });

            stepService.SetGoal(user.Id, request.DailyGoal);

            return Results.Ok(new
            {
                dailyGoal = request.DailyGoal,
                isDefaultGoal = false
            });
        })
        .WithName("SetStepGoal")
        .WithSummary("Nastavitev dnevnega cilja korakov");

        // Pregled dnevnega cilja korakov
        group.MapGet("/goal", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            StepService stepService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            var goal = stepService.GetGoal(user.Id);

            return Results.Ok(new
            {
                dailyGoal = goal ?? StepService.DefaultGoal,
                isDefaultGoal = goal is null
            });
        })
        .WithName("GetStepGoal")
        .WithSummary("Pregled dnevnega cilja korakov");

        // Zgodovina napredka v izbranem obdobju
        group.MapGet("/history", (
            DateOnly from,
            DateOnly to,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            StepService stepService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            if (from > to)
                return Results.BadRequest(new
                {
                    message = "Zacetni datum mora biti pred koncnim."
                });

            if (to.DayNumber - from.DayNumber > 366)
                return Results.BadRequest(new
                {
                    message = "Obdobje je lahko dolgo najvec 366 dni."
                });

            return Results.Ok(stepService.GetHistory(user.Id, from, to));
        })
        .WithName("GetStepHistory")
        .WithSummary("Zgodovina napredka korakov");

        // Napredek za izbrani datum
        group.MapGet("/{date}", (
            DateOnly date,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            StepService stepService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            return Results.Ok(stepService.GetProgress(user.Id, date));
        })
        .WithName("GetDailyStepProgress")
        .WithSummary("Napredek korakov za izbrani dan");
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

// Podatki, ki jih poslje uporabnik
public record StepGoalRequest(int DailyGoal);

// Napredek za posamezen dan
public record StepProgress(
    DateOnly Date,
    int Steps,
    int GoalSteps,
    bool IsDefaultGoal,
    double PercentComplete,
    int RemainingSteps,
    bool GoalReached);

// Shranjevanje ciljev in izracun napredka.
// Dejanske korake bere iz ActivityLogService.
public sealed class StepService
{
    public const int DefaultGoal = 10000;

    private readonly ActivityLogService _log;

    private readonly ConcurrentDictionary<Guid, int> _goals = new();

    public StepService(ActivityLogService log)
    {
        _log = log;
    }

    public void SetGoal(Guid userId, int dailyGoal)
    {
        _goals[userId] = dailyGoal;
    }

    // Vrne null, ce uporabnik cilja se ni nastavil
    public int? GetGoal(Guid userId)
    {
        return _goals.TryGetValue(userId, out var goal) ? goal : null;
    }

    public StepProgress GetProgress(Guid userId, DateOnly date)
    {
        var goal = GetGoal(userId);

        return BuildProgress(
            date,
            _log.GetSteps(userId, date),
            goal ?? DefaultGoal,
            goal is null);
    }

    // Samo dnevi z vnosom, od najstarejsega do najnovejsega
    public StepProgress[] GetHistory(Guid userId, DateOnly from, DateOnly to)
    {
        var goal = GetGoal(userId);

        return _log.GetStepHistory(userId, from, to)
            .Select(s => BuildProgress(
                s.Date,
                s.Steps,
                goal ?? DefaultGoal,
                goal is null))
            .ToArray();
    }

    public static StepProgress BuildProgress(
        DateOnly date,
        int steps,
        int goalSteps,
        bool isDefaultGoal)
    {
        var percent = Math.Round(
            steps * 100.0 / goalSteps,
            1,
            MidpointRounding.AwayFromZero);

        return new StepProgress(
            date,
            steps,
            goalSteps,
            isDefaultGoal,
            percent,
            Math.Max(0, goalSteps - steps),
            steps >= goalSteps);
    }
}