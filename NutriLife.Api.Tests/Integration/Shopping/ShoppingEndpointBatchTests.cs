using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests;

/// <summary>
/// Integracijski testi (paket) za nakupovalni seznam in cene (US20, US26).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ShoppingEndpointBatchTests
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
    /// Nakupovalni seznam (US20): validacija, CRUD in označevanje kupljenih artiklov.
    /// </summary>
    [TestMethod]
    public async Task Test_Shopping_CoversValidationCrudAndPurchasedState()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/shopping",
                new { name = " ", quantity = 1, unit = "pcs", recipeId = (string?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/shopping",
                new { name = "Milk", quantity = 0, unit = "l", recipeId = (string?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/shopping",
                new { name = "Milk", quantity = 1, unit = new string('u', 21), recipeId = (string?)null })).StatusCode);

        var created = await client.PostAsJsonAsync("/api/shopping",
            new { name = " Milk ", quantity = 2, unit = " l ", recipeId = (string?)null });
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);

        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = json.RootElement.GetProperty("id").GetGuid();

        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/shopping")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.PutAsJsonAsync($"/api/shopping/{Guid.NewGuid()}",
                new { name = "Bread", quantity = 1, unit = "pcs", recipeId = (string?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PutAsJsonAsync($"/api/shopping/{id}",
                new { name = "Bread", quantity = 3, unit = "pcs", recipeId = (string?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.PatchAsJsonAsync($"/api/shopping/{Guid.NewGuid()}/purchased?isPurchased=true",
                new { })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PatchAsync($"/api/shopping/{id}/purchased?isPurchased=true", null)).StatusCode);

        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.DeleteAsync($"/api/shopping/{Guid.NewGuid()}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.DeleteAsync($"/api/shopping/{id}")).StatusCode);
    }

    /// <summary>
    /// Cene (US26): javni pregled cen in ocena stroška nakupovalnega seznama.
    /// </summary>
    [TestMethod]
    public async Task Test_PriceEndpoints_CoversPublicLookupAndShoppingEstimate()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/prices/products?date=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/prices/offers?date=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.GetAsync("/api/prices/products/not-a-real-product?date=2026-12-14")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/prices/shopping-list?date=2026-12-14")).StatusCode);
    }
}
