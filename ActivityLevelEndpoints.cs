using System;
using System.Collections.Concurrent;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// Izbira stopnje telesne aktivnosti
public static class ActivityLevelEndpoints
{
    public static void MapActivityLevelEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/activity-level")
            .WithTags("Activity Level");

        // Izbira ali sprememba stopnje aktivnosti
        group.MapPut("", (
            ActivityLevelRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityLevelService levelService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            if (request.ActivityLevel is null || !Enum.IsDefined(request.ActivityLevel.Value))
                return Results.BadRequest(new
                {
                    message = "Stopnja aktivnosti mora biti Sedentary, Light, Moderate ali VeryActive."
                });

            var setting = levelService.Set(user.Id, request.ActivityLevel.Value);

            return Results.Ok(ToResponse(setting));
        })
        .WithName("SetActivityLevel")
        .WithSummary("Izbira stopnje telesne aktivnosti");

        // Pregled izbrane stopnje
        group.MapGet("", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityLevelService levelService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            var setting = levelService.Get(user.Id);

            return setting is null
                ? Results.NotFound(new { message = "Stopnja aktivnosti še ni izbrana." })
                : Results.Ok(ToResponse(setting));
        })
        .WithName("GetActivityLevel")
        .WithSummary("Pregled izbrane stopnje telesne aktivnosti");

        // Odstranitev izbire
        group.MapDelete("", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityLevelService levelService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            return levelService.Delete(user.Id)
                ? Results.NoContent()
                : Results.NotFound(new { message = "Stopnja aktivnosti še ni izbrana." });
        })
        .WithName("DeleteActivityLevel")
        .WithSummary("Odstranitev izbrane stopnje telesne aktivnosti");

        // Seznam možnih stopenj za izbiro
        group.MapGet("/options", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityLevelService levelService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            return Results.Ok(levelService.GetOptions());
        })
        .WithName("GetActivityLevelOptions")
        .WithSummary("Možne stopnje telesne aktivnosti");
    }

    private static object ToResponse(ActivityLevelSetting setting)
    {
        var option = ActivityLevelService.Describe(setting.Level);

        return new
        {
            setting.Level,
            option.Description,
            option.Factor,
            setting.UpdatedAtUtc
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

// Podatki, ki jih poslje uporabnik
public record ActivityLevelRequest(TargetActivityLevel? ActivityLevel);

// Shranjena izbira
public record ActivityLevelSetting(
    Guid UserId,
    TargetActivityLevel Level,
    DateTime UpdatedAtUtc);

// Ena od moznih stopenj za prikaz uporabniku
public record ActivityLevelOption(
    TargetActivityLevel Level,
    string Description,
    double Factor);

// Shranjevanje izbire (ena stopnja na uporabnika)
public sealed class ActivityLevelService
{
    private readonly ConcurrentDictionary<Guid, ActivityLevelSetting> _settings = new();

    public ActivityLevelSetting Set(Guid userId, TargetActivityLevel level)
    {
        var setting = new ActivityLevelSetting(userId, level, DateTime.UtcNow);

        _settings[userId] = setting;
        return setting;
    }

    public ActivityLevelSetting? Get(Guid userId)
    {
        return _settings.TryGetValue(userId, out var setting) ? setting : null;
    }

    public bool Delete(Guid userId)
    {
        return _settings.TryRemove(userId, out _);
    }

    public ActivityLevelOption[] GetOptions()
    {
        return Enum.GetValues<TargetActivityLevel>()
            .Select(Describe)
            .ToArray();
    }

    // Faktor se vzame iz DailyTargetService, da je definiran samo na enem mestu
    public static ActivityLevelOption Describe(TargetActivityLevel level)
    {
        var description = level switch
        {
            TargetActivityLevel.Sedentary => "Brez ali malo gibanja (sedeče delo)",
            TargetActivityLevel.Light => "Lahka aktivnost (1-3 treningi na teden)",
            TargetActivityLevel.Moderate => "Zmerna aktivnost (3-5 treningov na teden)",
            TargetActivityLevel.VeryActive => "Zelo aktiven (6-7 treningov na teden)",
            _ => string.Empty
        };

        return new ActivityLevelOption(
            level,
            description,
            DailyTargetService.GetActivityFactor(level));
    }
}