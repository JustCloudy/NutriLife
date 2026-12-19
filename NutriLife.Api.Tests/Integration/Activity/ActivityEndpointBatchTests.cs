using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests;

/// <summary>
/// Integracijski testi (paket) za aktivnosti, oceno kalorij in korake (US22–US24, US37).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ActivityEndpointBatchTests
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
    /// Koraki (US24): cilj, dnevni napredek in validacija obdobja zgodovine.
    /// </summary>
    [TestMethod]
    public async Task Test_Steps_CoversGoalProgressAndHistoryValidation()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/steps/goal", new { dailyGoal = 0 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/steps/goal")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PutAsJsonAsync("/api/steps/goal", new { dailyGoal = 8000 })).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/steps/goal")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/steps/history?from=2026-12-15&to=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/steps/history?from=2025-01-01&to=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/steps/history?from=2026-12-01&to=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/steps/2026-12-14")).StatusCode);
    }

    /// <summary>
    /// Ocena porabe kalorij (US23) in zgodovina aktivnosti (US37).
    /// </summary>
    [TestMethod]
    public async Task Test_ActivityCaloriesAndLog_CoversEstimateAndHistory()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/activity-calories/types")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/activity-calories/estimate",
                new { activityType = "Walking", intensity = "Moderate",
                      durationMinutes = 0, weightKg = 80.0 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PostAsJsonAsync("/api/activity-calories/estimate",
                new { activityType = "Walking", intensity = "Moderate",
                      durationMinutes = 30, weightKg = 80.0 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/activities",
                new { date = (string?)null, activityType = "Walking", intensity = "Low",
                      durationMinutes = 30, weightKg = 80.0 })).StatusCode);

        var created = await client.PostAsJsonAsync("/api/activities",
            new { date = "2026-12-14", activityType = "Walking", intensity = "Low",
                  durationMinutes = 30, weightKg = 80.0 });
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/activities/history?from=2026-12-15&to=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/activities/history?from=2025-01-01&to=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/activities/history?from=2026-12-01&to=2026-12-14&type=Walking")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/activities/summary/2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/activities/2026-12-14")).StatusCode);

        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var entryId = json.RootElement.GetProperty("entry").GetProperty("id").GetGuid();
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.DeleteAsync($"/api/activities/{Guid.NewGuid()}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/activities/{entryId}")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/activities/steps/2026-12-14",
                new { steps = -1 })).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PutAsJsonAsync("/api/activities/steps/2026-12-14",
                new { steps = 5000 })).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/activities/steps/2026-12-14")).StatusCode);
    }

    /// <summary>
    /// Ocena kalorij zavrne vsak neveljaven vnos (vrsta, intenzivnost, trajanje, teža).
    /// </summary>
    [TestMethod]
    public async Task Test_ActivityCalories_CoversAllValidationBranches()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        // ActivityType manjka
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/activity-calories/estimate",
                new { activityType = (string?)null, intensity = "Moderate",
                    durationMinutes = 30, weightKg = 80.0 })).StatusCode);

        // ActivityType ne obstaja
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/activity-calories/estimate",
                new { activityType = 999, intensity = "Moderate",
                    durationMinutes = 30, weightKg = 80.0 })).StatusCode);

        // Intensity ne obstaja
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/activity-calories/estimate",
                new { activityType = "Walking", intensity = 999,
                    durationMinutes = 30, weightKg = 80.0 })).StatusCode);

        // Trajanje presega dovoljeno vrednost
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/activity-calories/estimate",
                new { activityType = "Walking", intensity = "Moderate",
                    durationMinutes = 1441, weightKg = 80.0 })).StatusCode);

        // Premajhna teža
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/activity-calories/estimate",
                new { activityType = "Walking", intensity = "Moderate",
                    durationMinutes = 30, weightKg = 19.0 })).StatusCode);

        // Prevelika teža
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/activity-calories/estimate",
                new { activityType = "Walking", intensity = "Moderate",
                    durationMinutes = 30, weightKg = 501.0 })).StatusCode);

        // Intenzivnost ni podana – uporabi se privzeta Moderate
        var defaultIntensity = await client.PostAsJsonAsync(
            "/api/activity-calories/estimate",
            new { activityType = "Running", durationMinutes = 30, weightKg = 80.0 });

        Assert.AreEqual(HttpStatusCode.OK, defaultIntensity.StatusCode);

        using var json = JsonDocument.Parse(
            await defaultIntensity.Content.ReadAsStringAsync());

        Assert.AreEqual("Moderate",
            json.RootElement.GetProperty("intensity").GetString());
    }

    /// <summary>
    /// Endpointi za oceno kalorij brez žetona vrnejo 401.
    /// </summary>
    [TestMethod]
    public async Task Test_ActivityCalories_UnauthorizedRequests()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        // POST brez Authorization glave
        var estimate = await client.PostAsJsonAsync(
            "/api/activity-calories/estimate",
            new
            {
                activityType = "Walking",
                intensity = "Moderate",
                durationMinutes = 30,
                weightKg = 80.0
            });

        Assert.AreEqual(HttpStatusCode.Unauthorized, estimate.StatusCode);

        // GET brez Authorization glave
        var types = await client.GetAsync("/api/activity-calories/types");

        Assert.AreEqual(HttpStatusCode.Unauthorized, types.StatusCode);
    }

    /// <summary>
    /// Endpointi za oceno kalorij z napačnim žetonom vrnejo 401.
    /// </summary>
    [TestMethod]
    public async Task Test_ActivityCalories_InvalidAuthorizationHeader()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        // Napačna Authorization glava
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "Authorization", "Basic invalid-token");

        // POST z napačno Authorization glavo
        var estimate = await client.PostAsJsonAsync(
            "/api/activity-calories/estimate",
            new
            {
                activityType = "Walking",
                intensity = "Moderate",
                durationMinutes = 30,
                weightKg = 80.0
            });

        Assert.AreEqual(HttpStatusCode.Unauthorized, estimate.StatusCode);

        // GET z napačno Authorization glavo
        var types = await client.GetAsync("/api/activity-calories/types");

        Assert.AreEqual(HttpStatusCode.Unauthorized, types.StatusCode);
    }

    /// <summary>
    /// Endpointi dnevnika aktivnosti brez žetona vrnejo 401.
    /// </summary>
    [TestMethod]
    public async Task Test_ActivityLog_UnauthorizedEndpoints()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        const string date = "2026-12-19";

        // POST – dodajanje aktivnosti
        Assert.AreEqual(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/activities",
                new
                {
                    date,
                    activityType = "Walking",
                    intensity = "Moderate",
                    durationMinutes = 30,
                    weightKg = 80.0
                })).StatusCode);

        // PUT – vnos korakov
        Assert.AreEqual(HttpStatusCode.Unauthorized,
            (await client.PutAsJsonAsync(
                $"/api/activities/steps/{date}",
                new { steps = 5000 })).StatusCode);

        // GET – pregled korakov
        Assert.AreEqual(HttpStatusCode.Unauthorized,
            (await client.GetAsync(
                $"/api/activities/steps/{date}")).StatusCode);

        // GET – dnevni povzetek
        Assert.AreEqual(HttpStatusCode.Unauthorized,
            (await client.GetAsync(
                $"/api/activities/summary/{date}")).StatusCode);

        // DELETE – brisanje aktivnosti
        Assert.AreEqual(HttpStatusCode.Unauthorized,
            (await client.DeleteAsync(
                $"/api/activities/{Guid.NewGuid()}")).StatusCode);
    }

    /// <summary>
    /// Vnos aktivnosti zavrne neveljavno vrsto, intenzivnost, trajanje in težo.
    /// </summary>
    [TestMethod]
    public async Task Test_ActivityLog_ValidationBranches()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        const string url = "/api/activities";

        // Neveljavna vrsta aktivnosti (enum vrednost 999)
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(url,
                new
                {
                    date = "2026-12-19",
                    activityType = 999,
                    intensity = "Moderate",
                    durationMinutes = 30,
                    weightKg = 80.0
                })).StatusCode);

        // Manjkajoča vrsta aktivnosti
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(url,
                new
                {
                    date = "2026-12-19",
                    activityType = (string?)null,
                    intensity = "Moderate",
                    durationMinutes = 30,
                    weightKg = 80.0
                })).StatusCode);

        // Neveljavna intenzivnost
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(url,
                new
                {
                    date = "2026-12-19",
                    activityType = "Walking",
                    intensity = 999,
                    durationMinutes = 30,
                    weightKg = 80.0
                })).StatusCode);

        // Trajanje nad dovoljeno mejo 1440 minut
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(url,
                new
                {
                    date = "2026-12-19",
                    activityType = "Walking",
                    intensity = "Moderate",
                    durationMinutes = 1441,
                    weightKg = 80.0
                })).StatusCode);

        // Teža nad dovoljeno mejo 500 kg
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(url,
                new
                {
                    date = "2026-12-19",
                    activityType = "Walking",
                    intensity = "Moderate",
                    durationMinutes = 30,
                    weightKg = 501.0
                })).StatusCode);
}
}
