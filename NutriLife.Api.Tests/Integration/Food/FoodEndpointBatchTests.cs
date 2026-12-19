using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests;

/// <summary>
/// Integracijski testi (paket) za katalog živil, dnevnik in pretekle dni (US07–US12, US25).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class FoodEndpointBatchTests
{
    private static async Task<HttpClient> Authenticated(ApiFactory factory)
    {
        var client = factory.CreateApiClient();
        var id = Guid.NewGuid().ToString("N");
        var username = "batch" + id[..12];
        var email = $"batch-{id}@example.com";

        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { username, email, password = "Password123" });
        Assert.AreEqual(HttpStatusCode.Created, register.StatusCode,
            await register.Content.ReadAsStringAsync());

        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { emailOrUsername = email, password = "Password123" });
        Assert.AreEqual(HttpStatusCode.OK, login.StatusCode);

        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = json.RootElement.GetProperty("token").GetString();
        Assert.IsFalse(string.IsNullOrWhiteSpace(token));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>
    /// Katalog živil (US07): iskanje, dodajanje, validacija in iskanje po ID-ju.
    /// </summary>
    [TestMethod]
    public async Task Test_FoodCatalog_CoversSearchCreateValidationAndLookup()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/foods")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/foods/{Guid.NewGuid()}")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/foods",
                new { name = "x", category = "Test", caloriesPer100g = 10,
                      proteinGPer100g = 1, carbsGPer100g = 1, fatGPer100g = 1 })).StatusCode);

        var created = await client.PostAsJsonAsync("/api/foods",
            new { name = "Batch test food", category = "Test", caloriesPer100g = 120,
                  proteinGPer100g = 5, carbsGPer100g = 10, fatGPer100g = 3 });
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);

        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = json.RootElement.GetProperty("id").GetGuid();
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync($"/api/foods/{id}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/foods?query=Batch%20test")).StatusCode);
    }

    /// <summary>
    /// Prehranski dnevnik (US08–US10): ročni vnos, dnevnik, povzetek in brisanje.
    /// </summary>
    [TestMethod]
    public async Task Test_FoodLog_CoversManualEntryDiarySummaryAndDelete()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/food-log",
                new { foodId = (Guid?)null, foodName = "Test food", category = "Test",
                      quantityGrams = 0, date = "2026-12-14", mealType = "Lunch",
                      caloriesPer100g = 100, proteinGPer100g = 5,
                      carbsGPer100g = 10, fatGPer100g = 2, saveToCatalog = false })).StatusCode);

        var created = await client.PostAsJsonAsync("/api/food-log",
            new { foodId = (Guid?)null, foodName = "Manual batch food", category = "Test",
                  quantityGrams = 150, date = "2026-12-14", mealType = "Lunch",
                  caloriesPer100g = 100, proteinGPer100g = 5,
                  carbsGPer100g = 10, fatGPer100g = 2, saveToCatalog = true });
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);

        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = json.RootElement.GetProperty("id").GetGuid();

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/food-log?date=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/food-log/diary?date=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/food-log/summary?date=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.DeleteAsync($"/api/food-log/{Guid.NewGuid()}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/food-log/{id}")).StatusCode);
    }

    /// <summary>
    /// Pretekli dnevi (US12) in razmerje kalorij (US25) za različna obdobja.
    /// </summary>
    [TestMethod]
    public async Task Test_FoodHistoryAndEnergyBalance_CoversPeriodBranches()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/food-log/history?from=2026-12-15&to=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/food-log/history?from=2025-01-01&to=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/food-log/history?from=2026-12-01&to=2026-12-14&includeEntries=true&newestFirst=false")).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/energy-balance/2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/energy-balance?from=2026-12-15&to=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/energy-balance?from=2026-12-01&to=2026-12-14")).StatusCode);
    }
}
