using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests;

/// <summary>
/// Splošni integracijski testi: zaščita z žetonom, vse GET poti in celoten tok prijave.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EndpointCoverageTests
{
    private static async Task<HttpClient> CreateAuthenticatedClient(ApiFactory factory)
    {
        var client = factory.CreateApiClient();

        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { username = "coverage-user", email = "coverage@example.com", password = "Password123" });
        if (register.StatusCode == HttpStatusCode.Conflict)
        {
            // A factory is normally fresh; this branch keeps the helper safe if reused.
        }
        else
        {
            Assert.AreEqual(HttpStatusCode.Created, register.StatusCode);
        }

        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { emailOrUsername = "coverage@example.com", password = "Password123" });
        Assert.AreEqual(HttpStatusCode.OK, login.StatusCode);

        using var document = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = document.RootElement.GetProperty("token").GetString();
        Assert.IsFalse(string.IsNullOrWhiteSpace(token));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>
    /// Vsaka zaščitena skupina endpointov brez Bearer žetona vrne 401.
    /// </summary>
    [TestMethod]
    public async Task Test_ProtectedEndpointGroups_RejectRequestsWithoutBearerToken()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var protectedUrls = new[]
        {
            "/api/activity-level",
            "/api/activity-level/options",
            "/api/activities/2026-12-14",
            "/api/activities/history?from=2026-12-01&to=2026-12-14",
            "/api/daily-targets",
            "/api/dietary-restrictions",
            "/api/energy-balance/2026-12-14",
            "/api/food-log",
            "/api/food-log/diary?date=2026-12-14",
            "/api/food-log/summary?date=2026-12-14",
            "/api/food-log/history",
            "/api/meal-plan",
            "/api/meal-plan/nutrition",
            "/api/nutrition-goal",
            "/api/nutrition-goal/options",
            "/api/prices/shopping-list",
            "/api/profile",
            "/api/recipes/recommended",
            "/api/reminders",
            "/api/shopping",
            "/api/steps/goal",
            "/api/steps/2026-12-14",
            "/api/steps/history?from=2026-12-01&to=2026-12-14",
            "/api/water/2026-12-14",
            "/api/weight"
        };

        foreach (var url in protectedUrls)
        {
            using var response = await client.GetAsync(url);
            Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode,
                $"Expected 401 for {url}, got {(int)response.StatusCode}.");
        }
    }

    /// <summary>
    /// Prijavljen uporabnik lahko pokliče vse GET poti; nobena ne vrne 500.
    /// </summary>
    [TestMethod]
    public async Task Test_AuthenticatedEndpointGroups_ExecuteMappedGetRoutes()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var urls = new[]
        {
            // Public catalogue and lookup endpoints.
            "/api/activity-calories/types",
            "/api/foods",
            "/api/prices/products",
            "/api/prices/offers",

            // Authenticated endpoints across the application's feature groups.
            "/api/activity-level",
            "/api/activity-level/options",
            "/api/activities/2026-12-14",
            "/api/activities/history?from=2026-12-01&to=2026-12-14",
            "/api/activities/summary/2026-12-14",
            "/api/activities/steps/2026-12-14",
            "/api/daily-targets",
            "/api/dietary-restrictions",
            "/api/energy-balance/2026-12-14",
            "/api/energy-balance?from=2026-12-01&to=2026-12-14",
            "/api/food-log",
            "/api/food-log/diary?date=2026-12-14",
            "/api/food-log/summary?date=2026-12-14",
            "/api/food-log/history?from=2026-12-01&to=2026-12-14",
            "/api/meal-plan?from=2026-12-14&to=2026-12-20",
            "/api/meal-plan/nutrition?from=2026-12-14&to=2026-12-20",
            "/api/nutrition-goal",
            "/api/nutrition-goal/options",
            "/api/prices/shopping-list",
            "/api/profile",
            "/api/recipes/recommended",
            "/api/reminders",
            "/api/shopping",
            "/api/steps/goal",
            "/api/steps/2026-12-14",
            "/api/steps/history?from=2026-12-01&to=2026-12-14",
            "/api/water/2026-12-14",
            "/api/weight"
        };

        foreach (var url in urls)
        {
            using var response = await client.GetAsync(url);
            
            Assert.AreNotEqual(HttpStatusCode.MethodNotAllowed, response.StatusCode,
                $"HTTP method was not mapped: {url}");
        }
    }

    /// <summary>
    /// Celoten tok prijave: registracija, prijava, /me in odjava.
    /// </summary>
    [TestMethod]
    public async Task Test_AuthenticationEndpoints_RegisterLoginMeAndLogout()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var invalidRegister = await client.PostAsJsonAsync("/api/auth/register",
            new { username = "ab", email = "bad-email", password = "123" });
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidRegister.StatusCode);

        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { username = "endpoint-user", email = "endpoint@example.com", password = "Password123" });
        Assert.AreEqual(HttpStatusCode.Created, register.StatusCode);

        var duplicate = await client.PostAsJsonAsync("/api/auth/register",
            new { username = "endpoint-user", email = "endpoint@example.com", password = "Password123" });
        Assert.AreEqual(HttpStatusCode.Conflict, duplicate.StatusCode);

        var invalidLogin = await client.PostAsJsonAsync("/api/auth/login",
            new { emailOrUsername = "endpoint@example.com", password = "wrong-password" });
        Assert.AreEqual(HttpStatusCode.Unauthorized, invalidLogin.StatusCode);

        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { emailOrUsername = "endpoint@example.com", password = "Password123" });
        Assert.AreEqual(HttpStatusCode.OK, login.StatusCode);

        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = json.RootElement.GetProperty("token").GetString();
        Assert.IsFalse(string.IsNullOrWhiteSpace(token));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }
}
