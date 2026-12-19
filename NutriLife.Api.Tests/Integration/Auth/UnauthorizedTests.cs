using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests.Integration;

/// <summary>
/// Varnostni testi: vsak zaščiten endpoint brez veljavnega žetona vrne 401.
/// </summary>
[TestClass]
public sealed class UnauthorizedTests
{
    private const string Day = "2026-12-01";

    private static readonly string Id = Guid.NewGuid().ToString();

    private static readonly object Empty = new { };

    private static readonly (HttpMethod Method, string Url, object? Body)[] ProtectedEndpoints =
    [
        (HttpMethod.Post, "/api/activity-calories/estimate", Empty),
        (HttpMethod.Get, "/api/activity-calories/types", null),

        (HttpMethod.Put, "/api/activity-level", Empty),
        (HttpMethod.Get, "/api/activity-level", null),
        (HttpMethod.Delete, "/api/activity-level", null),
        (HttpMethod.Get, "/api/activity-level/options", null),

        (HttpMethod.Post, "/api/activities", Empty),
        (HttpMethod.Put, $"/api/activities/steps/{Day}", Empty),
        (HttpMethod.Get, $"/api/activities/steps/{Day}", null),
        (HttpMethod.Get, "/api/activities/history", null),
        (HttpMethod.Get, $"/api/activities/summary/{Day}", null),
        (HttpMethod.Get, $"/api/activities/{Day}", null),
        (HttpMethod.Delete, $"/api/activities/{Id}", null),

        (HttpMethod.Post, "/api/daily-targets/calculate", Empty),
        (HttpMethod.Put, "/api/daily-targets", Empty),
        (HttpMethod.Get, "/api/daily-targets", null),

        (HttpMethod.Put, "/api/dietary-restrictions", Empty),
        (HttpMethod.Patch, "/api/dietary-restrictions", Empty),
        (HttpMethod.Get, "/api/dietary-restrictions", null),
        (HttpMethod.Delete, "/api/dietary-restrictions", null),

        (HttpMethod.Post, "/api/food-log", Empty),
        (HttpMethod.Get, "/api/food-log", null),
        (HttpMethod.Get, "/api/food-log/diary", null),
        (HttpMethod.Get, "/api/food-log/summary", null),
        (HttpMethod.Delete, $"/api/food-log/{Id}", null),
        (HttpMethod.Get, "/api/food-log/history", null),

        (HttpMethod.Put, "/api/nutrition-goal", Empty),
        (HttpMethod.Get, "/api/nutrition-goal", null),
        (HttpMethod.Delete, "/api/nutrition-goal", null),
        (HttpMethod.Get, "/api/nutrition-goal/options", null),

        (HttpMethod.Put, "/api/profile", Empty),
        (HttpMethod.Patch, "/api/profile", Empty),
        (HttpMethod.Get, "/api/profile", null),

        (HttpMethod.Post, "/api/reminders", Empty),
        (HttpMethod.Get, "/api/reminders", null),
        (HttpMethod.Put, $"/api/reminders/{Id}", Empty),
        (HttpMethod.Delete, $"/api/reminders/{Id}", null),

        (HttpMethod.Post, "/api/shopping", Empty),
        (HttpMethod.Get, "/api/shopping", null),
        (HttpMethod.Put, $"/api/shopping/{Id}", Empty),
        (HttpMethod.Patch, $"/api/shopping/{Id}/purchased?isPurchased=true", null),
        (HttpMethod.Delete, $"/api/shopping/{Id}", null),
        (HttpMethod.Post, "/api/shopping/from-recipe", Empty),
        (HttpMethod.Post, "/api/shopping/from-meal-plan", null),

        (HttpMethod.Put, "/api/steps/goal", Empty),
        (HttpMethod.Get, "/api/steps/goal", null),
        (HttpMethod.Get, $"/api/steps/history?from={Day}&to={Day}", null),
        (HttpMethod.Get, $"/api/steps/{Day}", null),

        (HttpMethod.Post, "/api/water", Empty),
        (HttpMethod.Get, $"/api/water/{Day}", null),

        (HttpMethod.Post, "/api/weight", Empty),
        (HttpMethod.Get, "/api/weight", null),

        (HttpMethod.Get, $"/api/energy-balance/{Day}", null),
        (HttpMethod.Get, "/api/energy-balance", null),

        (HttpMethod.Get, "/api/recipes/recommended", null),

        (HttpMethod.Post, "/api/meal-plan", Empty),
        (HttpMethod.Get, "/api/meal-plan", null),
        (HttpMethod.Put, $"/api/meal-plan/{Id}", Empty),
        (HttpMethod.Delete, $"/api/meal-plan/{Id}", null),
        (HttpMethod.Get, "/api/meal-plan/nutrition", null),

        (HttpMethod.Get, "/api/prices/shopping-list", null)
    ];

    /// <summary>
    /// Vsak zaščiten endpoint v aplikaciji brez žetona vrne 401 Unauthorized.
    /// </summary>
    [TestMethod]
    public async Task Test_ProtectedEndpoints_WithoutToken_ReturnUnauthorized()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        foreach (var (method, url, body) in ProtectedEndpoints)
        {
            await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Unauthorized, method, url, null, body);
        }
    }

    /// <summary>
    /// Zaščiten endpoint z neznanim žetonom vrne 401 Unauthorized.
    /// </summary>
    [TestMethod]
    public async Task Test_ProtectedEndpoints_WithUnknownToken_ReturnUnauthorized()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Unauthorized, HttpMethod.Get, "/api/profile", "neveljaven-zeton");
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Unauthorized, HttpMethod.Get, "/api/weight", "neveljaven-zeton");
    }
}
