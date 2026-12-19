using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests;

/// <summary>
/// Integracijski testi (paket) za priporočila receptov in načrt obrokov (US16, US18, US19, US21).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class RecipeEndpointBatchTests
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
    /// Priporočila receptov (US16) in validacija sestavin doma (US18).
    /// </summary>
    [TestMethod]
    public async Task Test_RecipeDiscovery_CoversRecommendationAndPantryValidation()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/recipes/recommended?limit=0")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/recipes/recommended?goal=MaintainWeight&limit=5")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/recipes/by-ingredients",
                new { ingredients = Array.Empty<string>(), maxMissing = 2, respectRestrictions = false })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PostAsJsonAsync("/api/recipes/by-ingredients",
                new { ingredients = new[] { "egg", "milk" }, maxMissing = 2, respectRestrictions = false })).StatusCode);
    }

    /// <summary>
    /// Načrt obrokov (US19) in recept na nakupovalni seznam (US21): validacija in prazno obdobje.
    /// </summary>
    [TestMethod]
    public async Task Test_MealPlanAndRecipeShopping_CoversValidationAndEmptyPeriod()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/meal-plan?from=2026-12-01&to=2027-01-15")).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/meal-plan/nutrition?from=2026-12-01&to=2027-01-15")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/meal-plan",
                new { date = (string?)null, mealType = (string?)null,
                      recipeId = (string?)null, servings = (int?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/shopping/from-recipe",
                new { recipeId = " ", servings = (int?)null })).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/shopping/from-recipe",
                new { recipeId = "unknown", servings = 0 })).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync("/api/shopping/from-recipe",
                new { recipeId = "unknown-recipe", servings = 2 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsync("/api/shopping/from-meal-plan?from=2026-12-01&to=2027-01-15", null)).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PostAsync("/api/shopping/from-meal-plan?from=2026-12-01&to=2026-12-07", null)).StatusCode);
    }
}
