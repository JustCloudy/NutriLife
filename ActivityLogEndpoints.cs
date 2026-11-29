using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// Belezenje aktivnosti in korakov ter prikaz zgodovine
public static class ActivityLogEndpoints
{
    private const string EstimateNote =
        "Poraba kalorij je le priblizna ocena. Dejanska vrednost je odvisna od telesnih znacilnosti in intenzivnosti aktivnosti.";

    public static void MapActivityLogEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/activities")
            .WithTags("Activity Log");

        // Zapis nove aktivnosti
        group.MapPost("", (
            ActivityLogRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityLogService logService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            var error = Validate(request);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            var entry = logService.Add(
                user.Id,
                request.Date!.Value,
                request.ActivityType!.Value,
                request.Intensity ?? ActivityIntensity.Moderate,
                request.DurationMinutes,
                request.WeightKg);

            return Results.Created(
                $"/api/activities/{entry.Date:yyyy-MM-dd}",
                new
                {
                    entry,
                    isEstimate = true,
                    note = EstimateNote
                });
        })
        .WithName("AddActivityEntry")
        .WithSummary("Zapis aktivnosti z oceno porabe kalorij");

        // Vnos korakov za izbrani datum (ponovni vnos vrednost zamenja)
        group.MapPut("/steps/{date}", (
            DateOnly date,
            StepCountRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityLogService logService,
            StepService stepService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            if (request.Steps < 0 || request.Steps > 200000)
                return Results.BadRequest(new
                {
                    message = "Stevilo korakov mora biti med 0 in 200000."
                });

            logService.SetSteps(user.Id, date, request.Steps);

            return Results.Ok(stepService.GetProgress(user.Id, date));
        })
        .WithName("SetDailySteps")
        .WithSummary("Belezenje dnevnega stevila korakov");

        // Zabelezeni koraki za izbrani datum
        group.MapGet("/steps/{date}", (
            DateOnly date,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityLogService logService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            return Results.Ok(new
            {
                date,
                steps = logService.GetSteps(user.Id, date)
            });
        })
        .WithName("GetDailySteps")
        .WithSummary("Zabelezeni koraki za izbrani dan");

        // Prikaz zgodovine telesne aktivnosti
        // Neobvezni parametri: from, to (privzeto zadnjih 30 dni),
        // type (filter po vrsti aktivnosti), newestFirst (privzeto true)
        group.MapGet("/history", (
            DateOnly? from,
            DateOnly? to,
            ActivityType? type,
            bool? newestFirst,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityLogService logService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var (start, end) = ActivityLogService.ResolvePeriod(from, to, today);

            if (start > end)
                return Results.BadRequest(new
                {
                    message = "Zacetni datum mora biti pred koncnim."
                });

            if (end.DayNumber - start.DayNumber > 366)
                return Results.BadRequest(new
                {
                    message = "Obdobje je lahko dolgo najvec 366 dni."
                });

            var history = logService.GetDetailedHistory(
                user.Id,
                start,
                end,
                type,
                newestFirst ?? true);

            return Results.Ok(new
            {
                history,
                isEstimate = true,
                note = EstimateNote
            });
        })
        .WithName("GetActivityHistory")
        .WithSummary("Prikaz zgodovine telesne aktivnosti");

        // Dnevni povzetek: aktivnosti + koraki
        group.MapGet("/summary/{date}", (
            DateOnly date,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityLogService logService,
            StepService stepService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            return Results.Ok(new
            {
                date,
                steps = stepService.GetProgress(user.Id, date),
                activity = logService.GetDaySummary(user.Id, date),
                isEstimate = true,
                note = EstimateNote
            });
        })
        .WithName("GetDailyActivitySummary")
        .WithSummary("Dnevni povzetek: aktivnosti in koraki");

        // Aktivnosti za izbrani datum
        group.MapGet("/{date}", (
            DateOnly date,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityLogService logService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            return Results.Ok(new
            {
                summary = logService.GetDaySummary(user.Id, date),
                entries = logService.GetEntries(user.Id, date),
                isEstimate = true,
                note = EstimateNote
            });
        })
        .WithName("GetDailyActivities")
        .WithSummary("Aktivnosti za izbrani dan");

        // Brisanje aktivnosti
        group.MapDelete("/{id:guid}", (
            Guid id,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityLogService logService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            return logService.Delete(user.Id, id)
                ? Results.NoContent()
                : Results.NotFound(new { message = "Aktivnost ne obstaja." });
        })
        .WithName("DeleteActivityEntry")
        .WithSummary("Brisanje aktivnosti");
    }

    private static string? Validate(ActivityLogRequest request)
    {
        if (request.Date is null)
            return "Manjka datum aktivnosti (npr. 2026-11-22).";

        if (request.ActivityType is null || !Enum.IsDefined(request.ActivityType.Value))
            return "Vrsta aktivnosti mora biti Walking, Running ali Cycling.";

        if (request.Intensity is not null && !Enum.IsDefined(request.Intensity.Value))
            return "Intenzivnost mora biti Low, Moderate ali High.";

        if (request.DurationMinutes <= 0 || request.DurationMinutes > 1440)
            return "Trajanje mora biti med 1 in 1440 minutami.";

        if (request.WeightKg < 20 || request.WeightKg > 500)
            return "Teza mora biti med 20 in 500 kg.";

        return null;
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
public record ActivityLogRequest(
    DateOnly? Date,
    ActivityType? ActivityType,
    ActivityIntensity? Intensity,
    int DurationMinutes,
    double WeightKg);

public record StepCountRequest(int Steps);

// Shranjena aktivnost
public record ActivityLogEntry(
    Guid Id,
    Guid UserId,
    DateOnly Date,
    ActivityType ActivityType,
    ActivityIntensity Intensity,
    int DurationMinutes,
    double WeightKg,
    double Met,
    double CaloriesBurned);

// Zabelezeni koraki za en dan
public record StepLogEntry(DateOnly Date, int Steps);

// Povzetek enega dne
public record ActivityDaySummary(
    DateOnly Date,
    int Count,
    int TotalMinutes,
    double TotalCaloriesBurned);

// En dan v zgodovini: povzetek, koraki in posamezne aktivnosti
public record ActivityHistoryDay(
    DateOnly Date,
    int Count,
    int TotalMinutes,
    double TotalCaloriesBurned,
    int Steps,
    ActivityLogEntry[] Entries);

// Zgodovina za izbrano obdobje s skupnimi vrednostmi
public record ActivityHistoryResult(
    DateOnly From,
    DateOnly To,
    ActivityType? ActivityTypeFilter,
    int ActiveDays,
    int TotalActivities,
    int TotalMinutes,
    double TotalCaloriesBurned,
    double AverageCaloriesPerActiveDay,
    ActivityHistoryDay[] Days);

// Shranjevanje in pregled aktivnosti ter korakov
public sealed class ActivityLogService
{
    private const int DefaultPeriodDays = 30;

    private readonly ActivityCalorieService _calorieService;

    private readonly ConcurrentDictionary<Guid,
        ConcurrentDictionary<Guid, ActivityLogEntry>> _entries = new();

    private readonly ConcurrentDictionary<Guid,
        ConcurrentDictionary<DateOnly, int>> _steps = new();

    public ActivityLogService(ActivityCalorieService calorieService)
    {
        _calorieService = calorieService;
    }

    // ---- Aktivnosti ----

    public ActivityLogEntry Add(
        Guid userId,
        DateOnly date,
        ActivityType type,
        ActivityIntensity intensity,
        int durationMinutes,
        double weightKg)
    {
        var estimate = _calorieService.Estimate(
            type,
            intensity,
            durationMinutes,
            weightKg);

        var entry = new ActivityLogEntry(
            Guid.NewGuid(),
            userId,
            date,
            type,
            intensity,
            durationMinutes,
            weightKg,
            estimate.Met,
            estimate.CaloriesBurned);

        _entries
            .GetOrAdd(userId, _ => new ConcurrentDictionary<Guid, ActivityLogEntry>())
            [entry.Id] = entry;

        return entry;
    }

    public ActivityLogEntry[] GetEntries(Guid userId, DateOnly date)
    {
        if (!_entries.TryGetValue(userId, out var items))
            return Array.Empty<ActivityLogEntry>();

        return items.Values
            .Where(e => e.Date == date)
            .OrderBy(e => e.ActivityType)
            .ThenBy(e => e.DurationMinutes)
            .ToArray();
    }

    public ActivityDaySummary GetDaySummary(Guid userId, DateOnly date)
    {
        return BuildSummary(date, GetEntries(userId, date));
    }

    // Samo dnevi z vsaj eno aktivnostjo, od najstarejsega do najnovejsega
    public ActivityDaySummary[] GetHistory(Guid userId, DateOnly from, DateOnly to)
    {
        if (!_entries.TryGetValue(userId, out var items))
            return Array.Empty<ActivityDaySummary>();

        return items.Values
            .Where(e => e.Date >= from && e.Date <= to)
            .GroupBy(e => e.Date)
            .OrderBy(g => g.Key)
            .Select(g => BuildSummary(g.Key, g.ToArray()))
            .ToArray();
    }

    // Podrobna zgodovina: dnevi z aktivnostmi in koraki, skupne vrednosti obdobja.
    // Brez filtra se prikazejo tudi dnevi, ki imajo samo korake.
    // Z filtrom po vrsti se prikazejo samo dnevi z ustrezno aktivnostjo.
    public ActivityHistoryResult GetDetailedHistory(
        Guid userId,
        DateOnly from,
        DateOnly to,
        ActivityType? type,
        bool newestFirst)
    {
        var entries = Array.Empty<ActivityLogEntry>();

        if (_entries.TryGetValue(userId, out var items))
        {
            entries = items.Values
                .Where(e => e.Date >= from && e.Date <= to)
                .Where(e => type is null || e.ActivityType == type)
                .ToArray();
        }

        var dates = entries.Select(e => e.Date).ToList();

        if (type is null && _steps.TryGetValue(userId, out var stepDays))
        {
            dates.AddRange(stepDays
                .Where(d => d.Key >= from && d.Key <= to && d.Value > 0)
                .Select(d => d.Key));
        }

        var days = dates
            .Distinct()
            .Select(date =>
            {
                var dayEntries = entries
                    .Where(e => e.Date == date)
                    .OrderBy(e => e.ActivityType)
                    .ThenBy(e => e.DurationMinutes)
                    .ToArray();

                return new ActivityHistoryDay(
                    date,
                    dayEntries.Length,
                    dayEntries.Sum(e => e.DurationMinutes),
                    dayEntries.Sum(e => e.CaloriesBurned),
                    GetSteps(userId, date),
                    dayEntries);
            });

        var orderedDays = (newestFirst
            ? days.OrderByDescending(d => d.Date)
            : days.OrderBy(d => d.Date))
            .ToArray();

        var activeDays = entries.Select(e => e.Date).Distinct().Count();
        var totalCalories = entries.Sum(e => e.CaloriesBurned);

        var average = activeDays > 0
            ? Math.Round(totalCalories / activeDays, 1, MidpointRounding.AwayFromZero)
            : 0;

        return new ActivityHistoryResult(
            from,
            to,
            type,
            activeDays,
            entries.Length,
            entries.Sum(e => e.DurationMinutes),
            totalCalories,
            average,
            orderedDays);
    }

    // Ce obdobje ni podano, se uporabi zadnjih 30 dni (vkljucno z danasnjim)
    public static (DateOnly From, DateOnly To) ResolvePeriod(
        DateOnly? from,
        DateOnly? to,
        DateOnly today)
    {
        var end = to ?? today;
        var start = from ?? end.AddDays(-(DefaultPeriodDays - 1));

        return (start, end);
    }

    public bool Delete(Guid userId, Guid id)
    {
        return _entries.TryGetValue(userId, out var items)
            && items.TryRemove(id, out _);
    }

    // ---- Koraki ----

    // Koraki so dnevni seštevek, zato ponovni vnos vrednost zamenja
    public void SetSteps(Guid userId, DateOnly date, int steps)
    {
        _steps
            .GetOrAdd(userId, _ => new ConcurrentDictionary<DateOnly, int>())
            [date] = steps;
    }

    // Brez vnosa je stevilo korakov 0
    public int GetSteps(Guid userId, DateOnly date)
    {
        if (_steps.TryGetValue(userId, out var days) &&
            days.TryGetValue(date, out var steps))
        {
            return steps;
        }

        return 0;
    }

    // Samo dnevi z vnosom, od najstarejsega do najnovejsega
    public StepLogEntry[] GetStepHistory(Guid userId, DateOnly from, DateOnly to)
    {
        if (!_steps.TryGetValue(userId, out var days))
            return Array.Empty<StepLogEntry>();

        return days
            .Where(d => d.Key >= from && d.Key <= to)
            .OrderBy(d => d.Key)
            .Select(d => new StepLogEntry(d.Key, d.Value))
            .ToArray();
    }

    private static ActivityDaySummary BuildSummary(
        DateOnly date,
        ActivityLogEntry[] entries)
    {
        return new ActivityDaySummary(
            date,
            entries.Length,
            entries.Sum(e => e.DurationMinutes),
            entries.Sum(e => e.CaloriesBurned));
    }
}