using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests.Integration;

/// <summary>
/// Integracijski testi za prehranski cilj in izračun dnevnih ciljev (US04, US05, US32).
/// </summary>
[TestClass]
public sealed class GoalsIntegrationTests
{
    /// <summary>
    /// Prehranski cilj (US04, US32): 404, validacija, shranjevanje, možnosti in brisanje.
    /// </summary>
    [TestMethod]
    public async Task Test_NutritionGoal_SetGetDeleteAndOptions()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/nutrition-goal";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Get, url, token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Delete, url, token);

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token, new { });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token,
            new { goalType = "LoseWeight", targetWeightKg = 5 });

        var saved = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, url, token,
            new { goalType = "LoseWeight", targetWeightKg = 70 });
        Assert.AreEqual("LoseWeight", saved!.Value.GetProperty("goalType").GetString());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);

        var options = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url + "/options", token);
        Assert.AreEqual(3, options!.Value.GetArrayLength());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NoContent, HttpMethod.Delete, url, token);
    }

    /// <summary>
    /// Izračun dnevnih ciljev (US05) zavrne vsak neveljaven podatek in uspe z veljavnimi.
    /// </summary>
    [TestMethod]
    public async Task Test_DailyTargets_CalculateValidation()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/daily-targets/calculate";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, new { });

        object Body(int age = 30, object? sex = null, double height = 180, double weight = 80,
            object? level = null, object? goal = null) => new
        {
            age,
            sex = sex ?? "Male",
            heightCm = height,
            weightKg = weight,
            activityLevel = level,
            goalType = goal
        };

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Body(age: 10, level: "Light"));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Body(sex: 7, level: "Light"));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Body(height: 50, level: "Light"));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Body(weight: 10, level: "Light"));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Body());
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Body(level: 9));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Body(level: "Light", goal: 9));

        // Brez cilja v zahtevi in brez shranjenega cilja
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Body(level: "Light"));

        var result = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Post, url, token,
            Body(level: "VeryActive", goal: "GainMuscle"));
        Assert.IsTrue(result!.Value.GetProperty("calories").GetInt32() > 0);
    }

    /// <summary>
    /// Ročni dnevni cilji: premalo kalorij in negativna makrohranila sta zavrnjena.
    /// </summary>
    [TestMethod]
    public async Task Test_DailyTargets_ManualValidation()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/daily-targets";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token,
            new { calories = 500, proteinG = 100, carbsG = 200, fatG = 60 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token,
            new { calories = 2000, proteinG = -1, carbsG = 200, fatG = 60 });

        var saved = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, url, token,
            new { calories = 2000, proteinG = 150, carbsG = 200, fatG = 60 });
        Assert.AreEqual("Manual", saved!.Value.GetProperty("source").GetString());
    }
}
