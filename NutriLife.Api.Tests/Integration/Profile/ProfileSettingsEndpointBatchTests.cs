using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests;

/// <summary>
/// Integracijski testi (paket) za stopnjo aktivnosti in prehranske omejitve (US06, US33).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ProfileSettingsEndpointBatchTests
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
    /// Stopnja aktivnosti (US33): 404 brez izbire, 400 za neveljavno, nastavitev, možnosti in brisanje.
    /// </summary>
    [TestMethod]
    public async Task Test_ActivityLevel_CoversMissingInvalidSetOptionsAndDelete()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.GetAsync("/api/activity-level")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/activity-level",
                new { activityLevel = (string?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PutAsJsonAsync("/api/activity-level",
                new { activityLevel = "Moderate" })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.GetAsync("/api/activity-level")).StatusCode);

        var options = await client.GetAsync("/api/activity-level/options");
        Assert.AreEqual(HttpStatusCode.OK, options.StatusCode);

        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.DeleteAsync("/api/activity-level")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.DeleteAsync("/api/activity-level")).StatusCode);
    }

    /// <summary>
    /// Prehranske omejitve (US06): PUT, PATCH, GET in DELETE, vključno z napakami.
    /// </summary>
    [TestMethod]
    public async Task Test_DietaryRestrictions_CoversSetPatchGetAndDeleteBranches()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.GetAsync("/api/dietary-restrictions")).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/dietary-restrictions",
                new { allergies = new[] { " " }, intolerances = Array.Empty<string>(),
                      dietaryPreferences = Array.Empty<string>(), notes = (string?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PutAsJsonAsync("/api/dietary-restrictions",
                new { allergies = new[] { "peanuts" }, intolerances = Array.Empty<string>(),
                      dietaryPreferences = new[] { "vegetarian" }, notes = "test" })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PatchAsJsonAsync("/api/dietary-restrictions",
                new { allergies = (string[]?)null, intolerances = (string[]?)null,
                      dietaryPreferences = (string[]?)null, notes = (string?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PatchAsJsonAsync("/api/dietary-restrictions",
                new { allergies = (string[]?)null, intolerances = (string[]?)null,
                      dietaryPreferences = (string[]?)null, notes = new string('x', 501) })).StatusCode);

        Assert.AreEqual(HttpStatusCode.OK,
            (await client.PatchAsJsonAsync("/api/dietary-restrictions",
                new { allergies = new[] { "milk" }, intolerances = (string[]?)null,
                      dietaryPreferences = (string[]?)null, notes = (string?)null })).StatusCode);

        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.DeleteAsync("/api/dietary-restrictions")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.DeleteAsync("/api/dietary-restrictions")).StatusCode);
    }

    /// <summary>
    /// Opis neznane stopnje aktivnosti vrne prazen opis (privzeta veja).
    /// </summary>
    [TestMethod]
    public void Test_ActivityLevelService_DescribeInvalidLevel()
    {
        var option = ActivityLevelService.Describe(
            (TargetActivityLevel)999);

        Assert.AreEqual((TargetActivityLevel)999, option.Level);
        Assert.AreEqual(string.Empty, option.Description);
    }

    /// <summary>
    /// Endpointi za stopnjo aktivnosti brez žetona vrnejo 401.
    /// </summary>
    [TestMethod]
    public async Task Test_ActivityLevel_UnauthorizedRequests()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        // PUT – veljavna stopnja, vendar brez prijave
        var put = await client.PutAsJsonAsync(
            "/api/activity-level",
            new { activityLevel = "Moderate" });

        Assert.AreEqual(HttpStatusCode.Unauthorized, put.StatusCode);

        // GET
        var get = await client.GetAsync("/api/activity-level");
        Assert.AreEqual(HttpStatusCode.Unauthorized, get.StatusCode);

        // DELETE
        var delete = await client.DeleteAsync("/api/activity-level");
        Assert.AreEqual(HttpStatusCode.Unauthorized, delete.StatusCode);

        // OPTIONS
        var options = await client.GetAsync("/api/activity-level/options");
        Assert.AreEqual(HttpStatusCode.Unauthorized, options.StatusCode);
    }

    /// <summary>
    /// Endpointi za stopnjo aktivnosti z napačnim žetonom vrnejo 401.
    /// </summary>
    [TestMethod]
    public async Task Test_ActivityLevel_InvalidAuthorizationHeader()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "Authorization", "Basic invalid-token");

        // PUT z napačno avtorizacijo
        var put = await client.PutAsJsonAsync(
            "/api/activity-level",
            new { activityLevel = "Moderate" });

        Assert.AreEqual(HttpStatusCode.Unauthorized, put.StatusCode);

        // GET z napačno avtorizacijo
        var get = await client.GetAsync("/api/activity-level");

        Assert.AreEqual(HttpStatusCode.Unauthorized, get.StatusCode);

        // DELETE z napačno avtorizacijo
        var delete = await client.DeleteAsync("/api/activity-level");

        Assert.AreEqual(HttpStatusCode.Unauthorized, delete.StatusCode);

        // OPTIONS z napačno avtorizacijo
        var options = await client.GetAsync("/api/activity-level/options");

        Assert.AreEqual(HttpStatusCode.Unauthorized, options.StatusCode);
    }

        /// <summary>
        /// Neveljavna številska vrednost stopnje aktivnosti vrne 400.
        /// </summary>
        [TestMethod]
    public async Task Test_ActivityLevel_InvalidEnumValue()
    {
        using var factory = new ApiFactory();
        using var client = await Authenticated(factory);

        var response = await client.PutAsJsonAsync(
            "/api/activity-level",
            new { activityLevel = 999 });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
