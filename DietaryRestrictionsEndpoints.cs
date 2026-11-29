using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

public static class DietaryRestrictionsEndpoints
{
    public static void MapDietaryRestrictionsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/dietary-restrictions")
            .WithTags("Dietary Restrictions");

        // Nastavitev ali zamenjava alergij, intoleranc in prehranskih omejitev
        group.MapPut("", (
            DietaryRestrictionsRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            DietaryRestrictionsService restrictionsService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var error = Validate(request);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            var saved = restrictionsService.Set(
                user.Id,
                request.Allergies ?? Array.Empty<string>(),
                request.Intolerances ?? Array.Empty<string>(),
                request.DietaryPreferences ?? Array.Empty<string>(),
                request.Notes);

            return Results.Ok(ToResponse(saved));
        })
        .WithName("SetDietaryRestrictions")
        .WithSummary("Nastavitev alergij, intoleranc in prehranskih omejitev");

        // Delna posodobitev posameznih polj
        group.MapPatch("", (
            DietaryRestrictionsPatchRequest request,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            DietaryRestrictionsService restrictionsService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            if (request.Allergies is null &&
                request.Intolerances is null &&
                request.DietaryPreferences is null &&
                request.Notes is null)
            {
                return Results.BadRequest(new
                {
                    message = "Vnesi vsaj eno polje (allergies, intolerances, dietaryPreferences ali notes)."
                });
            }

            var error = ValidatePatch(request);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            var updated = restrictionsService.Update(
                user.Id,
                request.Allergies,
                request.Intolerances,
                request.DietaryPreferences,
                request.Notes);

            return updated is null
                ? Results.NotFound(new
                {
                    message = "Prehranske omejitve še niso vnesene. Najprej jih nastavi na PUT /api/dietary-restrictions."
                })
                : Results.Ok(ToResponse(updated));
        })
        .WithName("UpdateDietaryRestrictions")
        .WithSummary("Delna posodobitev alergij, intoleranc in prehranskih omejitev");

        // Pregled shranjenih omejitev
        group.MapGet("", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            DietaryRestrictionsService restrictionsService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var current = restrictionsService.Get(user.Id);
            return current is null
                ? Results.NotFound(new { message = "Prehranske omejitve še niso vnesene." })
                : Results.Ok(ToResponse(current));
        })
        .WithName("GetDietaryRestrictions")
        .WithSummary("Pregled alergij, intoleranc in prehranskih omejitev");

        // Brisanje shranjenih omejitev
        group.MapDelete("", (
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            DietaryRestrictionsService restrictionsService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            return restrictionsService.Delete(user.Id)
                ? Results.NoContent()
                : Results.NotFound(new { message = "Prehranske omejitve še niso vnesene." });
        })
        .WithName("DeleteDietaryRestrictions")
        .WithSummary("Brisanje alergij, intoleranc in prehranskih omejitev");
    }

    public static string? Validate(DietaryRestrictionsRequest request)
    {
        return ValidateListsAndNotes(
            request.Allergies,
            request.Intolerances,
            request.DietaryPreferences,
            request.Notes);
    }

    public static string? ValidatePatch(DietaryRestrictionsPatchRequest request)
    {
        return ValidateListsAndNotes(
            request.Allergies,
            request.Intolerances,
            request.DietaryPreferences,
            request.Notes);
    }

    private static string? ValidateListsAndNotes(
        IEnumerable<string>? allergies,
        IEnumerable<string>? intolerances,
        IEnumerable<string>? dietaryPreferences,
        string? notes)
    {
        if (allergies is not null && allergies.Any(string.IsNullOrWhiteSpace))
            return "Seznam alergij ne sme vsebovati praznih vnosov.";

        if (intolerances is not null && intolerances.Any(string.IsNullOrWhiteSpace))
            return "Seznam intoleranc ne sme vsebovati praznih vnosov.";

        if (dietaryPreferences is not null && dietaryPreferences.Any(string.IsNullOrWhiteSpace))
            return "Seznam prehranskih omejitev ne sme vsebovati praznih vnosov.";

        if (notes is not null && notes.Trim().Length > 500)
            return "Opomba je lahko dolga največ 500 znakov.";

        return null;
    }

    private static object ToResponse(UserDietaryRestrictions item) => new
    {
        item.Allergies,
        item.Intolerances,
        item.DietaryPreferences,
        item.Notes,
        item.UpdatedAtUtc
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

public record DietaryRestrictionsRequest(
    string[]? Allergies,
    string[]? Intolerances,
    string[]? DietaryPreferences,
    string? Notes);

public record DietaryRestrictionsPatchRequest(
    string[]? Allergies,
    string[]? Intolerances,
    string[]? DietaryPreferences,
    string? Notes);

public record UserDietaryRestrictions(
    Guid UserId,
    string[] Allergies,
    string[] Intolerances,
    string[] DietaryPreferences,
    string? Notes,
    DateTime UpdatedAtUtc);

public sealed class DietaryRestrictionsService
{
    private readonly ConcurrentDictionary<Guid, UserDietaryRestrictions> _items = new();

    public UserDietaryRestrictions Set(
        Guid userId,
        IEnumerable<string> allergies,
        IEnumerable<string> intolerances,
        IEnumerable<string> dietaryPreferences,
        string? notes)
    {
        var item = new UserDietaryRestrictions(
            userId,
            NormalizeList(allergies),
            NormalizeList(intolerances),
            NormalizeList(dietaryPreferences),
            NormalizeNotes(notes),
            DateTime.UtcNow);

        _items[userId] = item;
        return item;
    }

    public UserDietaryRestrictions? Update(
        Guid userId,
        IEnumerable<string>? allergies,
        IEnumerable<string>? intolerances,
        IEnumerable<string>? dietaryPreferences,
        string? notes)
    {
        if (!_items.TryGetValue(userId, out var existing))
            return null;

        var updated = existing with
        {
            Allergies = allergies is not null ? NormalizeList(allergies) : existing.Allergies,
            Intolerances = intolerances is not null ? NormalizeList(intolerances) : existing.Intolerances,
            DietaryPreferences = dietaryPreferences is not null
                ? NormalizeList(dietaryPreferences)
                : existing.DietaryPreferences,
            Notes = notes is not null ? NormalizeNotes(notes) : existing.Notes,
            UpdatedAtUtc = DateTime.UtcNow
        };

        _items[userId] = updated;
        return updated;
    }

    public UserDietaryRestrictions? Get(Guid userId)
    {
        return _items.TryGetValue(userId, out var item) ? item : null;
    }

    public bool Delete(Guid userId)
    {
        return _items.TryRemove(userId, out _);
    }

    private static string[] NormalizeList(IEnumerable<string> items)
    {
        return items
            .Select(x => x.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string? NormalizeNotes(string? notes)
    {
        if (notes is null)
            return null;

        var trimmed = notes.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}