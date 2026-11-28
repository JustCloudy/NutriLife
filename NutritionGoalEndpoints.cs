using System;
using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// US04 / US32 - Prehranski cilj
public static class NutritionGoalEndpoints
{
    public static void MapNutritionGoalEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/nutrition-goal")
            .WithTags("Nutrition Goal");

        // Nastavitev ali sprememba cilja
        group.MapPut("", (
            NutritionGoalRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            NutritionGoalService goalService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            var error = Validate(request);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            var goal = goalService.SetGoal(
                user.Id,
                request.GoalType!.Value,
                request.TargetWeightKg);

            return Results.Ok(new
            {
                goal.GoalType,
                goal.TargetWeightKg,
                goal.UpdatedAtUtc
            });
        })
        .WithName("SetNutritionGoal")
        .WithSummary("Nastavitev prehranskega cilja (US04, US32)");

        // Pregled trenutnega cilja
        group.MapGet("", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            NutritionGoalService goalService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            var goal = goalService.GetGoal(user.Id);

            return goal is null
                ? Results.NotFound(new { message = "Prehranski cilj še ni izbran." })
                : Results.Ok(new
                {
                    goal.GoalType,
                    goal.TargetWeightKg,
                    goal.UpdatedAtUtc
                });
        })
        .WithName("GetNutritionGoal")
        .WithSummary("Pregled prehranskega cilja (US04, US32)");

        // Odstranitev cilja
        group.MapDelete("", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            NutritionGoalService goalService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            return goalService.DeleteGoal(user.Id)
                ? Results.NoContent()
                : Results.NotFound(new { message = "Prehranski cilj še ni izbran." });
        })
        .WithName("DeleteNutritionGoal")
        .WithSummary("Odstranitev prehranskega cilja (US04, US32)");

        // Seznam možnih ciljev za izbiro
        group.MapGet("/options", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            return Results.Ok(new[]
            {
                new { value = NutritionGoalType.LoseWeight.ToString(), description = "Hujšanje" },
                new { value = NutritionGoalType.MaintainWeight.ToString(), description = "Vzdrževanje telesne teže" },
                new { value = NutritionGoalType.GainMuscle.ToString(), description = "Pridobivanje mišične mase" }
            });
        })
        .WithName("GetNutritionGoalOptions")
        .WithSummary("Možni prehranski cilji (US32)");
    }

    private static string? Validate(NutritionGoalRequest request)
    {
        if (request.GoalType is null || !Enum.IsDefined(request.GoalType.Value))
            return "Cilj mora biti LoseWeight, MaintainWeight ali GainMuscle.";

        if (request.TargetWeightKg is not null &&
            (request.TargetWeightKg < 20 || request.TargetWeightKg > 500))
            return "Ciljna teža mora biti med 20 in 500 kg.";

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

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NutritionGoalType
{
    LoseWeight,      // hujšanje
    MaintainWeight,  // vzdrževanje teže
    GainMuscle       // pridobivanje mišične mase
}

// Podatki, ki jih poslje uporabnik
public record NutritionGoalRequest(
    NutritionGoalType? GoalType,
    double? TargetWeightKg);

// Shranjeni cilj
public record NutritionGoal(
    Guid UserId,
    NutritionGoalType GoalType,
    double? TargetWeightKg,
    DateTime UpdatedAtUtc);

// Shranjevanje in pregled ciljev (en cilj na uporabnika)
public sealed class NutritionGoalService
{
    private readonly ConcurrentDictionary<Guid, NutritionGoal> _goals = new();

    public NutritionGoal SetGoal(
        Guid userId,
        NutritionGoalType goalType,
        double? targetWeightKg)
    {
        var goal = new NutritionGoal(
            userId,
            goalType,
            targetWeightKg,
            DateTime.UtcNow);

        _goals[userId] = goal;
        return goal;
    }

    public NutritionGoal? GetGoal(Guid userId)
    {
        return _goals.TryGetValue(userId, out var goal) ? goal : null;
    }

    public bool DeleteGoal(Guid userId)
    {
        return _goals.TryRemove(userId, out _);
    }
}