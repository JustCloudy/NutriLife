
using System;
using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests;

/// <summary>
/// Integracijski testi za /api/food-nutrition: hranilne vrednosti izdelka (US28, US34).
/// </summary>
[TestClass]
public sealed class FoodNutritionEndpointTests
{
    /// <summary>
    /// Količina 0 ali negativna količina vrne 400.
    /// </summary>
    [TestMethod]
    [DataRow(0.0)]
    [DataRow(-1.0)]
    [DataRow(-100.0)]
    [DataRow(10000.01)]
    [DataRow(15000.0)]
    public async Task Test_GetFoodNutrition_RejectsInvalidQuantity(double quantity)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var id = Guid.NewGuid();
        var url = $"/api/food-nutrition/{id}?quantity={quantity.ToString(CultureInfo.InvariantCulture)}";

        var response = await client.GetAsync(url);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// Hranilne vrednosti za neobstoječe živilo vrnejo 404.
    /// </summary>
    [TestMethod]
    public async Task Test_GetFoodNutrition_ReturnsNotFoundForUnknownFood()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var id = Guid.NewGuid();

        var response = await client.GetAsync(
            $"/api/food-nutrition/{id}?quantity=100");

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>
    /// Za 50 g živila se vrednosti pravilno preračunajo s 100 g na polovico.
    /// </summary>
    [TestMethod]
    public async Task Test_GetFoodNutrition_ReturnsCorrectValuesFor50Grams()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        // Pridobimo obstoječe živilo iz kataloga.
        var foodsResponse = await client.GetAsync("/api/foods");
        Assert.AreEqual(HttpStatusCode.OK, foodsResponse.StatusCode);

        using var foodsJson = JsonDocument.Parse(
            await foodsResponse.Content.ReadAsStringAsync());

        var food = foodsJson.RootElement
            .GetProperty("items")[0];

        var id = food.GetProperty("id").GetGuid();

        var calories = food.GetProperty("caloriesPer100g").GetDouble();
        var protein = food.GetProperty("proteinGPer100g").GetDouble();
        var carbs = food.GetProperty("carbsGPer100g").GetDouble();
        var fat = food.GetProperty("fatGPer100g").GetDouble();

        // Izračun hranilnih vrednosti za 50 g.
        var response = await client.GetAsync(
            $"/api/food-nutrition/{id}?quantity=50");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = json.RootElement;

        Assert.AreEqual(id, root.GetProperty("foodId").GetGuid());
        Assert.AreEqual(50.0, root.GetProperty("quantityGrams").GetDouble());

        var nutrition = root.GetProperty("nutritionForQuantity");

        Assert.AreEqual(
            Math.Round(calories * 0.5, 2),
            nutrition.GetProperty("calories").GetDouble());

        Assert.AreEqual(
            Math.Round(protein * 0.5, 2),
            nutrition.GetProperty("proteinG").GetDouble());

        Assert.AreEqual(
            Math.Round(carbs * 0.5, 2),
            nutrition.GetProperty("carbsG").GetDouble());

        Assert.AreEqual(
            Math.Round(fat * 0.5, 2),
            nutrition.GetProperty("fatG").GetDouble());
    }

    /// <summary>
    /// Največja dovoljena količina je še sprejeta (mejna vrednost).
    /// </summary>
    [TestMethod]
    public async Task Test_GetFoodNutrition_AcceptsMaximumQuantity()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var foodsResponse = await client.GetAsync("/api/foods");

        using var foodsJson = JsonDocument.Parse(
            await foodsResponse.Content.ReadAsStringAsync());

        var id = foodsJson.RootElement
            .GetProperty("items")[0]
            .GetProperty("id")
            .GetGuid();

        var response = await client.GetAsync(
            $"/api/food-nutrition/{id}?quantity=10000");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }
}
