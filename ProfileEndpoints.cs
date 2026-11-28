using System;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// US03 - Urejanje profila (starost, spol, visina, teza)
public static class ProfileEndpoints
{
    public static void MapProfileEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/profile")
            .WithTags("Profile");

        // Prvi vnos ali popolna zamenjava podatkov (vsa polja obvezna)
        group.MapPut("", (
            ProfileRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ProfileService profileService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            if (request.Age is null || request.Sex is null ||
                request.HeightCm is null || request.WeightKg is null)
            {
                return Results.BadRequest(new
                {
                    message = "Vnesi vse podatke: starost, spol, višino in težo."
                });
            }

            var error = Validate(request);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            var profile = profileService.Set(
                user.Id,
                request.Age.Value,
                request.Sex.Value,
                request.HeightCm.Value,
                request.WeightKg.Value);

            return Results.Ok(ToResponse(profile));
        })
        .WithName("SetProfile")
        .WithSummary("Vnos osebnih podatkov (US03)");

        // Popravek posameznih polj
        group.MapPatch("", (
            ProfileRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ProfileService profileService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            if (request.Age is null && request.Sex is null &&
                request.HeightCm is null && request.WeightKg is null)
            {
                return Results.BadRequest(new
                {
                    message = "Vnesi vsaj eno vrednost, ki jo želiš spremeniti."
                });
            }

            var error = Validate(request);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            var profile = profileService.Update(
                user.Id,
                request.Age,
                request.Sex,
                request.HeightCm,
                request.WeightKg);

            return profile is null
                ? Results.NotFound(new
                {
                    message = "Profil še ni vnesen. Najprej pošlji vse podatke na PUT /api/profile."
                })
                : Results.Ok(ToResponse(profile));
        })
        .WithName("UpdateProfile")
        .WithSummary("Urejanje posameznih podatkov profila (US03)");

        // Prikaz trenutnih podatkov
        group.MapGet("", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ProfileService profileService) =>
        {
            var user = GetUser(authorization, authService);

            if (user is null)
                return Results.Unauthorized();

            var profile = profileService.Get(user.Id);

            return profile is null
                ? Results.NotFound(new { message = "Profil še ni vnesen." })
                : Results.Ok(ToResponse(profile));
        })
        .WithName("GetProfile")
        .WithSummary("Prikaz osebnih podatkov (US03)");
    }

    // Preveri samo polja, ki so poslana (null = polje ni poslano)
    public static string? Validate(ProfileRequest request)
    {
        if (request.Age is not null && (request.Age < 15 || request.Age > 100))
            return "Starost mora biti med 15 in 100 let.";

        if (request.Sex is not null && !Enum.IsDefined(request.Sex.Value))
            return "Spol mora biti Male ali Female.";

        if (request.HeightCm is not null &&
            (request.HeightCm < 100 || request.HeightCm > 250))
            return "Višina mora biti med 100 in 250 cm.";

        if (request.WeightKg is not null &&
            (request.WeightKg < 20 || request.WeightKg > 500))
            return "Teža mora biti med 20 in 500 kg.";

        return null;
    }

    private static object ToResponse(UserProfile profile) => new
    {
        profile.Age,
        profile.Sex,
        profile.HeightCm,
        profile.WeightKg,
        profile.UpdatedAtUtc
    };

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

// Podatki, ki jih poslje uporabnik (pri PATCH je lahko poslano le del polj)
public record ProfileRequest(
    int? Age,
    TargetSex? Sex,
    double? HeightCm,
    double? WeightKg);

// Shranjeni profil
public record UserProfile(
    Guid UserId,
    int Age,
    TargetSex Sex,
    double HeightCm,
    double WeightKg,
    DateTime UpdatedAtUtc);

// Shranjevanje in urejanje profila (en profil na uporabnika)
public sealed class ProfileService
{
    private readonly ConcurrentDictionary<Guid, UserProfile> _profiles = new();

    public UserProfile Set(
        Guid userId,
        int age,
        TargetSex sex,
        double heightCm,
        double weightKg)
    {
        var profile = new UserProfile(
            userId,
            age,
            sex,
            heightCm,
            weightKg,
            DateTime.UtcNow);

        _profiles[userId] = profile;
        return profile;
    }

    // Spremeni samo poslana polja. Vrne null, ce profil se ne obstaja.
    public UserProfile? Update(
        Guid userId,
        int? age,
        TargetSex? sex,
        double? heightCm,
        double? weightKg)
    {
        if (!_profiles.TryGetValue(userId, out var existing))
            return null;

        var updated = existing with
        {
            Age = age ?? existing.Age,
            Sex = sex ?? existing.Sex,
            HeightCm = heightCm ?? existing.HeightCm,
            WeightKg = weightKg ?? existing.WeightKg,
            UpdatedAtUtc = DateTime.UtcNow
        };

        _profiles[userId] = updated;
        return updated;
    }

    public UserProfile? Get(Guid userId)
    {
        return _profiles.TryGetValue(userId, out var profile) ? profile : null;
    }
}