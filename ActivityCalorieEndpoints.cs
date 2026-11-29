using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// US23 - Ocena porabe kalorij pri aktivnosti
public static class ActivityCalorieEndpoints
{
    public static void MapActivityCalorieEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/activity-calories")
            .WithTags("Activity Calories");

        // Izracun ocene porabe kalorij
        group.MapPost("/estimate", (
            ActivityCalorieRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityCalorieService calorieService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            var error = Validate(request);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            var intensity = request.Intensity ?? ActivityIntensity.Moderate;

            var result = calorieService.Estimate(
                request.ActivityType!.Value,
                intensity,
                request.DurationMinutes,
                request.WeightKg);

            return Results.Ok(new
            {
                result.ActivityType,
                result.Intensity,
                result.DurationMinutes,
                result.WeightKg,
                result.Met,
                result.CaloriesBurned,
                isEstimate = true,
                note = "Poraba kalorij je le priblizna ocena. Dejanska vrednost je odvisna od telesnih znacilnosti in intenzivnosti aktivnosti."
            });
        })
        .WithName("EstimateActivityCalories")
        .WithSummary("Ocena porabe kalorij pri aktivnosti (US23)");

        // Seznam podprtih aktivnosti z vrednostmi MET
        group.MapGet("/types", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ActivityCalorieService calorieService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            return Results.Ok(calorieService.GetAll());
        })
        .WithName("GetActivityTypes")
        .WithSummary("Podprte aktivnosti in njihove vrednosti MET (US23)");
    }

    private static string? Validate(ActivityCalorieRequest request)
    {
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

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActivityType
{
    Walking,    // hoja
    Running,    // tek
    Cycling     // kolesarjenje
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActivityIntensity
{
    Low,
    Moderate,
    High
}

// Podatki, ki jih poslje uporabnik
public record ActivityCalorieRequest(
    ActivityType? ActivityType,
    ActivityIntensity? Intensity,
    int DurationMinutes,
    double WeightKg);

// Rezultat izracuna
public record ActivityCalorieResult(
    ActivityType ActivityType,
    ActivityIntensity Intensity,
    int DurationMinutes,
    double WeightKg,
    double Met,
    double CaloriesBurned);

// Vrednost MET za posamezno aktivnost in intenzivnost
public record ActivityMetInfo(
    ActivityType ActivityType,
    ActivityIntensity Intensity,
    double Met);

// Izracun porabe kalorij
public sealed class ActivityCalorieService
{
    private static readonly Dictionary<(ActivityType, ActivityIntensity), double> MetValues = new()
    {
        { (ActivityType.Walking, ActivityIntensity.Low), 2.8 },
        { (ActivityType.Walking, ActivityIntensity.Moderate), 3.5 },
        { (ActivityType.Walking, ActivityIntensity.High), 5.0 },

        { (ActivityType.Running, ActivityIntensity.Low), 8.3 },
        { (ActivityType.Running, ActivityIntensity.Moderate), 9.8 },
        { (ActivityType.Running, ActivityIntensity.High), 11.5 },

        { (ActivityType.Cycling, ActivityIntensity.Low), 4.0 },
        { (ActivityType.Cycling, ActivityIntensity.Moderate), 8.0 },
        { (ActivityType.Cycling, ActivityIntensity.High), 10.0 }
    };

    public double GetMet(ActivityType type, ActivityIntensity intensity)
    {
        return MetValues[(type, intensity)];
    }

    // kalorije = MET * teza (kg) * trajanje (ure)
    public ActivityCalorieResult Estimate(
        ActivityType type,
        ActivityIntensity intensity,
        int durationMinutes,
        double weightKg)
    {
        var met = GetMet(type, intensity);
        var calories = met * weightKg * (durationMinutes / 60.0);

        return new ActivityCalorieResult(
            type,
            intensity,
            durationMinutes,
            weightKg,
            met,
            Math.Round(calories, 0, MidpointRounding.AwayFromZero));
    }

    public ActivityMetInfo[] GetAll()
    {
        return MetValues
            .OrderBy(x => x.Key.Item1)
            .ThenBy(x => x.Key.Item2)
            .Select(x => new ActivityMetInfo(x.Key.Item1, x.Key.Item2, x.Value))
            .ToArray();
    }
}