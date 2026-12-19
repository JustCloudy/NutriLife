using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests;

/// <summary>
/// Integracijski testi (paket) za prehranski cilj in dnevne cilje (US04, US05).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class GoalsEndpointBatchTests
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
    /// Prehranski cilj (US04, US32): validacija, shranjevanje, branje, brisanje in seznam možnosti.
    /// </summary>
    [TestMethod]
    public async Task Test_NutritionGoal_CoversValidationCrudAndOptions()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.GetAsync("/api/nutrition-goal")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/nutrition-goal",
                new { goalType = (string?)null, targetWeightKg = (double?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/nutrition-goal",
                new { goalType = "LoseWeight", targetWeightKg = 10.0 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PutAsJsonAsync("/api/nutrition-goal",
                new { goalType = "LoseWeight", targetWeightKg = 72.0 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/nutrition-goal")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/nutrition-goal/options")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.DeleteAsync("/api/nutrition-goal")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.DeleteAsync("/api/nutrition-goal")).StatusCode);
    }

    /// <summary>
    /// Dnevni cilji (US05): ročni vnos in samodejni izračun iz podatkov uporabnika.
    /// </summary>
    [TestMethod]
    public async Task Test_DailyTargets_CoversManualAndCalculatedTargets()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.GetAsync("/api/daily-targets")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/daily-targets",
                new { calories = 500, proteinG = 100, carbsG = 100, fatG = 50 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/daily-targets",
                new { calories = 2000, proteinG = 1001, carbsG = 100, fatG = 50 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PutAsJsonAsync("/api/daily-targets",
                new { calories = 2000, proteinG = 120, carbsG = 220, fatG = 65 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/daily-targets")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/daily-targets/calculate",
                new { age = (int?)null, sex = (string?)null, heightCm = (double?)null,
                      weightKg = (double?)null, activityLevel = (string?)null,
                      goalType = (string?)null })).StatusCode);

        var calculated = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = "Male", heightCm = 180.0, weightKg = 80.0,
                  activityLevel = "Moderate", goalType = "MaintainWeight" });
        Assert.AreEqual(HttpStatusCode.OK, calculated.StatusCode);
    }
}
