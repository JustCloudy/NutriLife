using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests.Integration;

/// <summary>
/// Integracijski testi za vodo, težo in opomnike (US27, US29, US38).
/// </summary>
[TestClass]
public sealed class TrackingIntegrationTests
{
    private const string Day = "2026-12-01";

    /// <summary>
    /// Voda (US38) in teža (US29): prazen začetek, validacija, vnosi in sprememba teže.
    /// </summary>
    [TestMethod]
    public async Task Test_WaterAndWeight()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);

        // Voda (US38)
        var emptyWater = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"/api/water/{Day}", token);
        Assert.AreEqual(0, emptyWater!.Value.GetProperty("totalMl").GetInt32());
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/water", token, new { date = Day, amountMl = 0 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, "/api/water", token, new { date = Day, amountMl = 250 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, "/api/water", token, new { date = Day, amountMl = 500 });
        var water = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"/api/water/{Day}", token);
        Assert.AreEqual(750, water!.Value.GetProperty("totalMl").GetInt32());

        // Teza (US29)
        var emptyWeight = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/weight", token);
        Assert.AreEqual(0, emptyWeight!.Value.GetProperty("count").GetInt32());
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/weight", token, new { date = Day, weightKg = 0 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/weight", token, new { weightKg = 80 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, "/api/weight", token, new { date = Day, weightKg = 80 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, "/api/weight", token, new { date = "2026-12-05", weightKg = 78.5 });
        var weight = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/weight", token);
        Assert.AreEqual(-1.5m, weight!.Value.GetProperty("changeKg").GetDecimal());
    }

    /// <summary>
    /// Opomniki (US27): prazen seznam, validacija, ustvarjanje, sprememba in brisanje.
    /// </summary>
    [TestMethod]
    public async Task Test_Reminders_FullFlow()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/reminders";

        var empty = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);
        Assert.AreEqual(0, empty!.Value.GetArrayLength());
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Put, $"{url}/{Guid.NewGuid()}", token,
            new { type = "Water", time = "09:00:00" });

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, new { time = "09:00:00" });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, new { type = "Water" });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token,
            new { type = "Water", time = "09:00:00", message = new string('m', 201) });

        var created = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, url, token,
            new { type = "Meal", time = "12:00:00", message = "  Kosilo  " });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, url, token,
            new { type = "Water", time = "08:00:00" });
        var id = created!.Value.GetProperty("id").GetString();

        var list = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);
        Assert.AreEqual(2, list!.Value.GetArrayLength());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, $"{url}/{id}", token, new { time = "10:00:00" });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Put, $"{url}/{Guid.NewGuid()}", token,
            new { type = "Water", time = "09:00:00" });
        var updated = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, $"{url}/{id}", token,
            new { type = "Activity", time = "18:00:00", isActive = false });
        Assert.IsFalse(updated!.Value.GetProperty("isActive").GetBoolean());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NoContent, HttpMethod.Delete, $"{url}/{id}", token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Delete, $"{url}/{id}", token);
    }
}
