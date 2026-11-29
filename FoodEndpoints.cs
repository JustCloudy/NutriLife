using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

// US07 - Ročno iskanje živil
public static class FoodEndpoints
{
    public static void MapFoodEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/foods")
            .WithTags("Foods");

        // Iskanje živil po imenu ali kategoriji
        group.MapGet("", (
            string? query,
            string? category,
            FoodService foodService) =>
        {
            var results = foodService.Search(query, category);

            return Results.Ok(new
            {
                count = results.Length,
                query = string.IsNullOrWhiteSpace(query) ? null : query.Trim(),
                category = string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
                items = results.Select(ToResponse).ToArray()
            });
        })
        .WithName("SearchFoods")
        .WithSummary("Ročno iskanje živil po imenu ali kategoriji (US07)");

        // Podrobnosti posameznega živila
        group.MapGet("/{id:guid}", (Guid id, FoodService foodService) =>
        {
            var item = foodService.GetById(id);
            return item is null
                ? Results.NotFound(new { message = "Živilo s tem ID-jem ne obstaja." })
                : Results.Ok(ToResponse(item));
        })
        .WithName("GetFoodById")
        .WithSummary("Podrobnosti živila (US07)");

        // Dodajanje novega živila v katalog (vrednosti na 100 g)
        group.MapPost("", (CreateFoodRequest request, FoodService foodService) =>
        {
            var error = Validate(request);
            if (error is not null)
                return Results.BadRequest(new { message = error });

            var created = foodService.Add(
                request.Name!,
                request.Category ?? "Splošno",
                request.CaloriesPer100g!.Value,
                request.ProteinGPer100g!.Value,
                request.CarbsGPer100g!.Value,
                request.FatGPer100g!.Value);

            return Results.Created($"/api/foods/{created.Id}", ToResponse(created));
        })
        .WithName("CreateFood")
        .WithSummary("Dodajanje živila v katalog na 100 g");
    }

    public static string? Validate(CreateFoodRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length < 2)
            return "Ime živila mora imeti vsaj 2 znaka.";

        if (request.Name.Trim().Length > 120)
            return "Ime živila je lahko dolgo največ 120 znakov.";

        if (request.Category is not null && request.Category.Trim().Length > 60)
            return "Kategorija je lahko dolga največ 60 znakov.";

        if (request.CaloriesPer100g is null || request.CaloriesPer100g < 0 || request.CaloriesPer100g > 1000)
            return "Kalorije na 100 g morajo biti med 0 in 1000.";

        if (request.ProteinGPer100g is null || request.ProteinGPer100g < 0 || request.ProteinGPer100g > 100)
            return "Beljakovine na 100 g morajo biti med 0 in 100 g.";

        if (request.CarbsGPer100g is null || request.CarbsGPer100g < 0 || request.CarbsGPer100g > 100)
            return "Ogljikovi hidrati na 100 g morajo biti med 0 in 100 g.";

        if (request.FatGPer100g is null || request.FatGPer100g < 0 || request.FatGPer100g > 100)
            return "Maščobe na 100 g morajo biti med 0 in 100 g.";

        return null;
    }

    private static object ToResponse(FoodItem item) => new
    {
        item.Id,
        item.Name,
        item.Category,
        item.CaloriesPer100g,
        item.ProteinGPer100g,
        item.CarbsGPer100g,
        item.FatGPer100g
    };
}

public record CreateFoodRequest(
    string? Name,
    string? Category,
    double? CaloriesPer100g,
    double? ProteinGPer100g,
    double? CarbsGPer100g,
    double? FatGPer100g);

public record FoodItem(
    Guid Id,
    string Name,
    string Category,
    double CaloriesPer100g,
    double ProteinGPer100g,
    double CarbsGPer100g,
    double FatGPer100g);

public sealed class FoodService
{
    private readonly ConcurrentDictionary<Guid, FoodItem> _foods = new();

    public FoodService()
    {
        SeedDefaultFoods();
    }

    public FoodItem[] Search(string? query, string? category)
    {
        var normalizedQuery = string.IsNullOrWhiteSpace(query)
            ? null
            : query.Trim();

        var normalizedCategory = string.IsNullOrWhiteSpace(category)
            ? null
            : category.Trim();

        return _foods.Values
            .Where(f =>
                (normalizedQuery is null ||
                 f.Name.Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase)) &&
                (normalizedCategory is null ||
                 f.Category.Equals(normalizedCategory, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(f => f.Name)
            .ToArray();
    }

    public FoodItem? GetById(Guid id)
    {
        return _foods.TryGetValue(id, out var item) ? item : null;
    }

    public FoodItem Add(
        string name,
        string category,
        double caloriesPer100g,
        double proteinGPer100g,
        double carbsGPer100g,
        double fatGPer100g)
    {
        var cleanName = name.Trim();
        var cleanCategory = string.IsNullOrWhiteSpace(category) ? "Splošno" : category.Trim();

        var existing = _foods.Values.FirstOrDefault(f =>
            f.Name.Equals(cleanName, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            var updated = existing with
            {
                Category = cleanCategory,
                CaloriesPer100g = caloriesPer100g,
                ProteinGPer100g = proteinGPer100g,
                CarbsGPer100g = carbsGPer100g,
                FatGPer100g = fatGPer100g
            };

            _foods[existing.Id] = updated;
            return updated;
        }

        var item = new FoodItem(
            Guid.NewGuid(),
            cleanName,
            cleanCategory,
            caloriesPer100g,
            proteinGPer100g,
            carbsGPer100g,
            fatGPer100g);

        _foods[item.Id] = item;
        return item;
    }

    private void SeedDefaultFoods()
    {
        var defaults = new[]
        {
            ("Piščančja prsa (surova)", "Meso", 120, 22.5, 0, 2.6),
            ("Ovsena kaša", "Žita", 372, 13.5, 60.0, 7.0),
            ("Beli riž (kuhan)", "Žita", 130, 2.7, 28.2, 0.3),
            ("Jajca (cela)", "Jajca in mlečni izdelki", 143, 12.6, 0.7, 9.5),
            ("Grški jogurt (0–2 % maščob)", "Jajca in mlečni izdelki", 68, 9.5, 4.0, 1.5),
            ("Banana", "Sadje", 89, 1.1, 22.8, 0.3),
            ("Jabolko", "Sadje", 52, 0.3, 13.8, 0.2),
            ("Brokoli", "Zelenjava", 34, 2.8, 6.6, 0.4),
            ("Oljčno olje", "Maščobe", 884, 0, 0, 100.0),
            ("Losos (file)", "Ribe", 208, 20.4, 0, 13.4)
        };

        foreach (var (name, category, kcal, p, c, f) in defaults)
        {
            var id = Guid.NewGuid();
            _foods[id] = new FoodItem(id, name, category, kcal, p, c, f);
        }
    }
}
