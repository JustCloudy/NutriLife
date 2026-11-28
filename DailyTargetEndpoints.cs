using System;
using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// US05 - Dnevni cilji kalorij in makrohranil
public static class DailyTargetEndpoints
{
    public static void MapDailyTargetEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/daily-targets")
            .WithTags("Daily Targets");

        // Izracun in shranjevanje dnevnih ciljev
        group.MapPost("/calculate", (
            DailyTargetRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            DailyTargetService targetService,
            NutritionGoalService goalService,
            ProfileService profileService,
            ActivityLevelService levelService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            // Manjkajoce osebne podatke vzamemo iz profila (US03)
            var profile = profileService.Get(user.Id);

            var age = request.Age ?? profile?.Age;
            var sex = request.Sex ?? profile?.Sex;
            var heightCm = request.HeightCm ?? profile?.HeightCm;
            var weightKg = request.WeightKg ?? profile?.WeightKg;

            // Ce stopnja aktivnosti ni poslana, uporabimo izbrano stopnjo
            var activityLevel = request.ActivityLevel ?? levelService.Get(user.Id)?.Level;

            var error = Validate(
                age,
                sex,
                heightCm,
                weightKg,
                activityLevel,
                request.GoalType);

            if (error is not null)
                return Results.BadRequest(new { message = error });

            // Ce uporabnik ni poslal cilja, uporabimo shranjeni prehranski cilj (US04)
            var goalType = request.GoalType ?? goalService.GetGoal(user.Id)?.GoalType;
            if (goalType is null)
                return Results.BadRequest(new
                {
                    message = "Izberi prehranski cilj (goalType) ali ga najprej nastavi na /api/nutrition-goal."
                });

            var calculation = targetService.Calculate(
                age!.Value,
                sex!.Value,
                heightCm!.Value,
                weightKg!.Value,
                activityLevel!.Value,
                goalType.Value);

            var target = targetService.Save(user.Id, calculation, "Calculated");

            return Results.Ok(new
            {
                goalType,
                activityLevel,
                calculation.Bmr,
                calculation.Tdee,
                target.Calories,
                target.ProteinG,
                target.CarbsG,
                target.FatG,
                isEstimate = true,
                note = "Vrednosti so priblizna ocena in niso nadomestilo za nasvet strokovnjaka."
            });
        })
        .WithName("CalculateDailyTargets")
        .WithSummary("Izracun dnevnih ciljev kalorij in makrohranil (US05)");

        // Rocna nastavitev ciljev
        group.MapPut("", (
            ManualTargetRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            DailyTargetService targetService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            if (request.Calories < 800 || request.Calories > 10000)
                return Results.BadRequest(new { message = "Kalorije morajo biti med 800 in 10000." });

            if (request.ProteinG < 0 || request.ProteinG > 1000 ||
                request.CarbsG < 0 || request.CarbsG > 1000 ||
                request.FatG < 0 || request.FatG > 1000)
                return Results.BadRequest(new { message = "Makrohranila morajo biti med 0 in 1000 g." });

            var calculation = new DailyTargetCalculation(
                0, 0, request.Calories, request.ProteinG, request.CarbsG, request.FatG);

            return Results.Ok(targetService.Save(user.Id, calculation, "Manual"));
        })
        .WithName("SetDailyTargets")
        .WithSummary("Rocna nastavitev dnevnih ciljev (US05)");

        // Pregled shranjenih ciljev
        group.MapGet("", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            DailyTargetService targetService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            var target = targetService.GetTarget(user.Id);

            return target is null
                ? Results.NotFound(new { message = "Dnevni cilji še niso nastavljeni." })
                : Results.Ok(target);
        })
        .WithName("GetDailyTargets")
        .WithSummary("Pregled dnevnih ciljev (US05)");
    }

    // Preveri koncne vrednosti (poslane v zahtevi ali vzete iz profila / izbrane stopnje)
    private static string? Validate(
        int? age,
        TargetSex? sex,
        double? heightCm,
        double? weightKg,
        TargetActivityLevel? activityLevel,
        NutritionGoalType? goalType)
    {
        if (age is null || sex is null || heightCm is null || weightKg is null)
            return "Manjkajo osebni podatki (starost, spol, višina, teža). Vnesi jih v profil (/api/profile) ali jih pošlji v zahtevi.";

        if (age < 15 || age > 100)
            return "Starost mora biti med 15 in 100 let.";

        if (!Enum.IsDefined(sex.Value))
            return "Spol mora biti Male ali Female.";

        if (heightCm < 100 || heightCm > 250)
            return "Visina mora biti med 100 in 250 cm.";

        if (weightKg < 20 || weightKg > 500)
            return "Teza mora biti med 20 in 500 kg.";

        if (activityLevel is null)
            return "Izberi stopnjo aktivnosti na /api/activity-level ali jo pošlji v zahtevi (activityLevel).";

        if (!Enum.IsDefined(activityLevel.Value))
            return "Stopnja aktivnosti mora biti Sedentary, Light, Moderate ali VeryActive.";

        if (goalType is not null && !Enum.IsDefined(goalType.Value))
            return "Cilj mora biti LoseWeight, MaintainWeight ali GainMuscle.";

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
public enum TargetSex
{
    Male,
    Female
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TargetActivityLevel
{
    Sedentary,   // brez ali malo gibanja
    Light,       // 1-3 treningi na teden
    Moderate,    // 3-5 treningov na teden
    VeryActive   // 6-7 treningov na teden
}

// Podatki, ki jih poslje uporabnik.
// Starost, spol, visina, teza in stopnja aktivnosti so neobvezni:
// ce jih ni, se vzamejo iz profila oziroma izbrane stopnje aktivnosti.
public record DailyTargetRequest(
    int? Age,
    TargetSex? Sex,
    double? HeightCm,
    double? WeightKg,
    TargetActivityLevel? ActivityLevel,
    NutritionGoalType? GoalType);

public record ManualTargetRequest(
    int Calories,
    int ProteinG,
    int CarbsG,
    int FatG);

// Rezultat izracuna
public record DailyTargetCalculation(
    double Bmr,
    double Tdee,
    int Calories,
    int ProteinG,
    int CarbsG,
    int FatG);

// Shranjeni dnevni cilji
public record DailyTarget(
    Guid UserId,
    int Calories,
    int ProteinG,
    int CarbsG,
    int FatG,
    string Source,
    DateTime UpdatedAtUtc);

// Izracun in shranjevanje dnevnih ciljev
public sealed class DailyTargetService
{
    private const int MinCalories = 1200;

    private readonly ConcurrentDictionary<Guid, DailyTarget> _targets = new();

    public DailyTargetCalculation Calculate(
        int age,
        TargetSex sex,
        double heightCm,
        double weightKg,
        TargetActivityLevel level,
        NutritionGoalType goal)
    {
        // Mifflin-St Jeor
        var bmr = 10 * weightKg + 6.25 * heightCm - 5 * age
                  + (sex == TargetSex.Male ? 5 : -161);

        var tdee = bmr * GetActivityFactor(level);

        var calories = (int)Math.Round(
            tdee + GetCalorieAdjustment(goal),
            0,
            MidpointRounding.AwayFromZero);
        calories = Math.Max(MinCalories, calories);

        var proteinG = (int)Math.Round(
            weightKg * GetProteinPerKg(goal),
            0,
            MidpointRounding.AwayFromZero);

        var fatG = (int)Math.Round(
            calories * 0.25 / 9,
            0,
            MidpointRounding.AwayFromZero);

        var carbsKcal = calories - proteinG * 4 - fatG * 9;
        var carbsG = (int)Math.Max(
            0,
            Math.Round(carbsKcal / 4.0, 0, MidpointRounding.AwayFromZero));

        return new DailyTargetCalculation(
            Math.Round(bmr, 0, MidpointRounding.AwayFromZero),
            Math.Round(tdee, 0, MidpointRounding.AwayFromZero),
            calories,
            proteinG,
            carbsG,
            fatG);
    }

    public DailyTarget Save(Guid userId, DailyTargetCalculation calculation, string source)
    {
        var target = new DailyTarget(
            userId,
            calculation.Calories,
            calculation.ProteinG,
            calculation.CarbsG,
            calculation.FatG,
            source,
            DateTime.UtcNow);

        _targets[userId] = target;
        return target;
    }

    public DailyTarget? GetTarget(Guid userId)
    {
        return _targets.TryGetValue(userId, out var target) ? target : null;
    }

    // Javna, da jo uporablja tudi ActivityLevelService (en vir za faktorje)
    public static double GetActivityFactor(TargetActivityLevel level) => level switch
    {
        TargetActivityLevel.Sedentary => 1.2,
        TargetActivityLevel.Light => 1.375,
        TargetActivityLevel.Moderate => 1.55,
        TargetActivityLevel.VeryActive => 1.725,
        _ => 1.2
    };

    private static int GetCalorieAdjustment(NutritionGoalType goal) => goal switch
    {
        NutritionGoalType.LoseWeight => -500,
        NutritionGoalType.GainMuscle => 300,
        _ => 0
    };

    private static double GetProteinPerKg(NutritionGoalType goal) => goal switch
    {
        NutritionGoalType.LoseWeight => 2.0,
        NutritionGoalType.GainMuscle => 1.8,
        _ => 1.6
    };
}