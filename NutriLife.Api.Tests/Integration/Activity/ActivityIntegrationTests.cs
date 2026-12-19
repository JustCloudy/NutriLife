using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests.Integration;

/// <summary>
/// Integracijski testi za oceno kalorij, aktivnosti, korake in razmerje kalorij (US22–US25, US37).
/// </summary>
[TestClass]
public sealed class ActivityIntegrationTests
{
    private const string Day = "2026-12-01";

    /// <summary>
    /// Ocena kalorij (US23): validacija vseh polj, uspešen izračun 245 kcal za 1 h hoje in seznam MET vrednosti.
    /// </summary>
    [TestMethod]
    public async Task Test_ActivityCalories_EstimateAndTypes()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/activity-calories/estimate";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token,
            new { durationMinutes = 30, weightKg = 70 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token,
            new { activityType = "Running", intensity = 9, durationMinutes = 30, weightKg = 70 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token,
            new { activityType = "Running", durationMinutes = 0, weightKg = 70 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token,
            new { activityType = "Running", durationMinutes = 30, weightKg = 10 });

        var result = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Post, url, token,
            new { activityType = "Walking", durationMinutes = 60, weightKg = 70 });
        Assert.AreEqual(245, result!.Value.GetProperty("caloriesBurned").GetDouble(), 0.01);

        var types = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/activity-calories/types", token);
        Assert.AreEqual(9, types!.Value.GetArrayLength());
    }

    /// <summary>
    /// Dnevnik aktivnosti (US22, US37): validacija, vnos, koraki, zgodovina s filtrom in brisanje.
    /// </summary>
    [TestMethod]
    public async Task Test_Activities_LogStepsHistoryAndDelete()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/activities";

        // Validacija
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token,
            new { activityType = "Running", durationMinutes = 30, weightKg = 70 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token,
            new { date = Day, durationMinutes = 30, weightKg = 70 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token,
            new { date = Day, activityType = "Running", intensity = 9, durationMinutes = 30, weightKg = 70 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token,
            new { date = Day, activityType = "Running", durationMinutes = 0, weightKg = 70 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token,
            new { date = Day, activityType = "Running", durationMinutes = 30, weightKg = 600 });

        var created = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, url, token,
            new { date = Day, activityType = "Cycling", intensity = "High", durationMinutes = 45, weightKg = 70 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, url, token,
            new { date = "2026-12-02", activityType = "Walking", durationMinutes = 30, weightKg = 70 });
        var entryId = created!.Value.GetProperty("entry").GetProperty("id").GetString();

        // Koraki
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, $"{url}/steps/{Day}", token, new { steps = -1 });
        var progress = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, $"{url}/steps/{Day}", token, new { steps = 8000 });
        Assert.AreEqual(8000, progress!.Value.GetProperty("steps").GetInt32());
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, $"{url}/steps/2026-12-03", token, new { steps = 4000 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}/steps/{Day}", token);

        // Zgodovina (US37)
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Get, $"{url}/history?from=2026-12-05&to={Day}", token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Get, $"{url}/history?from=2025-01-01&to=2026-12-01", token);
        var history = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get,
            $"{url}/history?from=2026-11-30&to=2026-12-05", token);
        Assert.AreEqual(3, history!.Value.GetProperty("history").GetProperty("days").GetArrayLength());
        var filtered = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get,
            $"{url}/history?from=2026-11-30&to=2026-12-05&type=Cycling&newestFirst=false", token);
        Assert.AreEqual(1, filtered!.Value.GetProperty("history").GetProperty("days").GetArrayLength());
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}/history", token);

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}/summary/{Day}", token);
        var dayResult = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}/{Day}", token);
        Assert.AreEqual(1, dayResult!.Value.GetProperty("entries").GetArrayLength());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Delete, $"{url}/{Guid.NewGuid()}", token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NoContent, HttpMethod.Delete, $"{url}/{entryId}", token);
    }

    /// <summary>
    /// Koraki (US24): privzeti in lasten cilj, zgodovina z validacijo obdobja in dosežen cilj.
    /// </summary>
    [TestMethod]
    public async Task Test_Steps_GoalHistoryAndProgress()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);

        var defaultGoal = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/steps/goal", token);
        Assert.IsTrue(defaultGoal!.Value.GetProperty("isDefaultGoal").GetBoolean());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, "/api/steps/goal", token, new { dailyGoal = 0 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, "/api/steps/goal", token, new { dailyGoal = 6000 });
        var goal = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/steps/goal", token);
        Assert.AreEqual(6000, goal!.Value.GetProperty("dailyGoal").GetInt32());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, $"/api/activities/steps/{Day}", token, new { steps = 7000 });

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Get, $"/api/steps/history?from=2026-12-05&to={Day}", token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Get, $"/api/steps/history?from=2025-01-01&to={Day}", token);
        var history = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get,
            $"/api/steps/history?from=2026-11-30&to=2026-12-02", token);
        Assert.AreEqual(1, history!.Value.GetArrayLength());

        var progress = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"/api/steps/{Day}", token);
        Assert.IsTrue(progress!.Value.GetProperty("goalReached").GetBoolean());
    }

    /// <summary>
    /// Razmerje kalorij (US25): 800 kcal zaužito, 245 kcal porabljeno, za dan in za obdobje.
    /// </summary>
    [TestMethod]
    public async Task Test_EnergyBalance_DayAndPeriod()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, "/api/food-log", token,
            new { foodName = "Kosilo", quantityGrams = 100, date = Day, mealType = "Lunch", caloriesPer100g = 800, proteinGPer100g = 30, carbsGPer100g = 80, fatGPer100g = 30 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, "/api/activities", token,
            new { date = Day, activityType = "Walking", durationMinutes = 60, weightKg = 70 });

        var day = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"/api/energy-balance/{Day}", token);
        var balance = day!.Value.GetProperty("day");
        Assert.AreEqual(800, balance.GetProperty("consumedCalories").GetDouble(), 0.01);
        Assert.AreEqual(245, balance.GetProperty("burnedCalories").GetDouble(), 0.01);
        Assert.AreEqual(555, balance.GetProperty("netCalories").GetDouble(), 0.01);

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Get,
            $"/api/energy-balance?from=2026-12-05&to={Day}", token);
        var period = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get,
            $"/api/energy-balance?from=2026-11-30&to=2026-12-02", token);
        Assert.AreEqual(3, period!.Value.GetProperty("balance").GetProperty("days").GetArrayLength());
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/energy-balance", token);
    }
}
