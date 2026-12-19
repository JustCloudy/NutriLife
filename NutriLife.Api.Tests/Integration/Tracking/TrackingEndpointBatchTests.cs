using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests;

/// <summary>
/// Integracijski testi (paket) za opomnike, vodo in težo (US27, US29, US38).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TrackingEndpointBatchTests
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
    /// Opomniki (US27): validacija, ustvarjanje, sprememba in brisanje.
    /// </summary>
    [TestMethod]
    public async Task Test_Reminders_CoversValidationCreateUpdateAndDelete()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/reminders",
                new { type = (string?)null, time = "09:00:00", message = (string?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/reminders",
                new { type = "Water", time = (string?)null, message = (string?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/reminders",
                new { type = "Water", time = "09:00:00", message = new string('x', 201) })).StatusCode);

        var created = await client.PostAsJsonAsync("/api/reminders",
            new { type = "Water", time = "09:00:00", message = "Drink water" });
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);

        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = createdJson.RootElement.GetProperty("id").GetGuid();

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/reminders")).StatusCode);

        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.PutAsJsonAsync($"/api/reminders/{Guid.NewGuid()}",
                new { type = "Meal", time = "12:00:00", message = "Lunch", isActive = false })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PutAsJsonAsync($"/api/reminders/{id}",
                new { type = "Meal", time = "12:00:00", message = "Lunch", isActive = false })).StatusCode);

        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.DeleteAsync($"/api/reminders/{Guid.NewGuid()}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/reminders/{id}")).StatusCode);
    }

    /// <summary>
    /// Voda (US38) in teža (US29): validacija, vnos in pregled.
    /// </summary>
    [TestMethod]
    public async Task Test_WaterAndWeight_CoverValidationCreateAndRead()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/water",
                new { date = "2026-12-14", amountMl = 0 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/water",
                new { date = "2026-12-14", amountMl = 250 })).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/water/2026-12-14")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/weight",
                new { date = "2026-12-14", weightKg = 0 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/weight",
                new { date = "0001-01-01", weightKg = 75.0 })).StatusCode);

        Assert.AreEqual(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/weight",
                new { date = "2026-12-13", weightKg = 80.0 })).StatusCode);
        Assert.AreEqual(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/weight",
                new { date = "2026-12-14", weightKg = 79.0 })).StatusCode);

        var history = await client.GetAsync("/api/weight");
        Assert.AreEqual(HttpStatusCode.OK, history.StatusCode);
        using var historyJson = JsonDocument.Parse(await history.Content.ReadAsStringAsync());
        Assert.AreEqual(2, historyJson.RootElement.GetProperty("count").GetInt32());
    }
}
