
using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

// US28 - Hranilne vrednosti izdelka
public static class FoodNutritionEndpoints
{
    public static void MapFoodNutritionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/food-nutrition")
            .WithTags("Food Nutrition");

        // Prikaz hranilnih vrednosti glede na izbrano količino živila
        group.MapGet("/{id:guid}", (
            Guid id,
            double quantity,
            FoodService foodService) =>
        {
            if (quantity <= 0 || quantity > 10000)
            {
                return Results.BadRequest(new
                {
                    message = "Količina mora biti večja od 0 g in največ 10000 g."
                });
            }

            var food = foodService.GetById(id);

            if (food is null)
            {
                return Results.NotFound(new
                {
                    message = "Živilo s tem ID-jem ne obstaja."
                });
            }

            var multiplier = quantity / 100.0;

            return Results.Ok(new
            {
                FoodId = food.Id,
                FoodName = food.Name,
                QuantityGrams = quantity,

                NutritionPer100g = new
                {
                    food.CaloriesPer100g,
                    food.ProteinGPer100g,
                    food.CarbsGPer100g,
                    food.FatGPer100g
                },

                NutritionForQuantity = new
                {
                    Calories = Math.Round(food.CaloriesPer100g * multiplier, 2),
                    ProteinG = Math.Round(food.ProteinGPer100g * multiplier, 2),
                    CarbsG = Math.Round(food.CarbsGPer100g * multiplier, 2),
                    FatG = Math.Round(food.FatGPer100g * multiplier, 2)
                }
            });
        })
        .WithName("GetFoodNutrition")
        .WithSummary("Prikaz hranilnih vrednosti živila glede na količino (US28)");
    }
}
