using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests;

/// <summary>
/// Integracijski testi za /api/profile (US03, US31).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ProfileEndpointTests
{
    private static async Task<HttpClient> CreateAuthenticatedClient(ApiFactory factory)
    {
        var client = factory.CreateApiClient();
        var suffix = Guid.NewGuid().ToString("N");
        var email = $"profile-{suffix}@example.com";
        var username = $"profile-{suffix[..12]}";

        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { username, email, password = "Password123" });
        Assert.AreEqual(HttpStatusCode.Created, register.StatusCode);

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
    /// GET /api/profile brez žetona vrne 401.
    /// </summary>
    [TestMethod]
    public async Task Test_GetProfile_ReturnsUnauthorizedWithoutToken()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var response = await client.GetAsync("/api/profile");

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>
    /// GET /api/profile vrne 404, dokler profil ne obstaja.
    /// </summary>
    [TestMethod]
    public async Task Test_GetProfile_ReturnsNotFoundWhenProfileDoesNotExist()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.GetAsync("/api/profile");

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>
    /// PUT /api/profile brez žetona vrne 401.
    /// </summary>
    [TestMethod]
    public async Task Test_PutProfile_ReturnsUnauthorizedWithoutToken()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var response = await client.PutAsJsonAsync("/api/profile",
            new { age = 30, sex = 0, heightCm = 180, weightKg = 80 });

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>
    /// PUT /api/profile brez obveznega polja vrne 400.
    /// </summary>
    [TestMethod]
    public async Task Test_PutProfile_ReturnsBadRequestWhenRequiredFieldIsMissing()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.PutAsJsonAsync("/api/profile",
            new { age = 30, sex = 0, heightCm = 180 });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// PUT /api/profile zavrne vsako vrednost izven dovoljenega razpona (starost, spol, višina, teža).
    /// </summary>
    [TestMethod]
    [DataRow(14, 0, 180.0, 80.0)]
    [DataRow(101, 0, 180.0, 80.0)]
    [DataRow(30, 99, 180.0, 80.0)]
    [DataRow(30, 0, 99.0, 80.0)]
    [DataRow(30, 0, 251.0, 80.0)]
    [DataRow(30, 0, 180.0, 19.0)]
    [DataRow(30, 0, 180.0, 501.0)]
    public async Task Test_PutProfile_RejectsValuesOutsideAllowedRanges(
        int age, int sex, double heightCm, double weightKg)
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.PutAsJsonAsync("/api/profile",
            new { age, sex, heightCm, weightKg });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// PUT /api/profile z veljavnimi podatki ustvari profil (US03, US31).
    /// </summary>
    [TestMethod]
    public async Task Test_PutProfile_CreatesProfileWithValidValues()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.PutAsJsonAsync("/api/profile",
            new { age = 30, sex = 0, heightCm = 180.0, weightKg = 80.0 });

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.AreEqual(30, json.RootElement.GetProperty("age").GetInt32());
        Assert.AreEqual(180.0, json.RootElement.GetProperty("heightCm").GetDouble());
        Assert.AreEqual(80.0, json.RootElement.GetProperty("weightKg").GetDouble());

        var get = await client.GetAsync("/api/profile");
        Assert.AreEqual(HttpStatusCode.OK, get.StatusCode);
    }

    /// <summary>
    /// Ponovni PUT v celoti zamenja obstoječi profil.
    /// </summary>
    [TestMethod]
    public async Task Test_PutProfile_ReplacesExistingProfile()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var first = await client.PutAsJsonAsync("/api/profile",
            new { age = 30, sex = 0, heightCm = 180.0, weightKg = 80.0 });
        Assert.AreEqual(HttpStatusCode.OK, first.StatusCode);

        var second = await client.PutAsJsonAsync("/api/profile",
            new { age = 35, sex = 1, heightCm = 170.0, weightKg = 65.0 });
        Assert.AreEqual(HttpStatusCode.OK, second.StatusCode);

        using var json = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        Assert.AreEqual(35, json.RootElement.GetProperty("age").GetInt32());
        Assert.AreEqual(170.0, json.RootElement.GetProperty("heightCm").GetDouble());
        Assert.AreEqual(65.0, json.RootElement.GetProperty("weightKg").GetDouble());
    }

    /// <summary>
    /// PATCH /api/profile brez žetona vrne 401.
    /// </summary>
    [TestMethod]
    public async Task Test_PatchProfile_ReturnsUnauthorizedWithoutToken()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var response = await client.PatchAsJsonAsync("/api/profile",
            new { age = 31 });

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>
    /// PATCH brez katerega koli polja vrne 400.
    /// </summary>
    [TestMethod]
    public async Task Test_PatchProfile_ReturnsBadRequestWhenNoFieldsAreProvided()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.PatchAsJsonAsync("/api/profile",
            new { age = (int?)null, sex = (int?)null, heightCm = (double?)null, weightKg = (double?)null });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// PATCH na neobstoječ profil vrne 404.
    /// </summary>
    [TestMethod]
    public async Task Test_PatchProfile_ReturnsNotFoundWhenProfileDoesNotExist()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.PatchAsJsonAsync("/api/profile",
            new { age = 31 });

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>
    /// PATCH z neveljavno vrednostjo (npr. starost 200) vrne 400.
    /// </summary>
    [TestMethod]
    public async Task Test_PatchProfile_RejectsInvalidPartialValue()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        await client.PutAsJsonAsync("/api/profile",
            new { age = 30, sex = 0, heightCm = 180.0, weightKg = 80.0 });

        var response = await client.PatchAsJsonAsync("/api/profile",
            new { age = 14 });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// PATCH spremeni samo poslano polje, ostala ostanejo nespremenjena.
    /// </summary>
    [TestMethod]
    public async Task Test_PatchProfile_UpdatesOnlyProvidedField()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        await client.PutAsJsonAsync("/api/profile",
            new { age = 30, sex = 0, heightCm = 180.0, weightKg = 80.0 });

        var response = await client.PatchAsJsonAsync("/api/profile",
            new { age = 31 });

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.AreEqual(31, json.RootElement.GetProperty("age").GetInt32());
        Assert.AreEqual(180.0, json.RootElement.GetProperty("heightCm").GetDouble());
        Assert.AreEqual(80.0, json.RootElement.GetProperty("weightKg").GetDouble());
    }

    /// <summary>
    /// Profil enega uporabnika ni viden drugemu uporabniku.
    /// </summary>
    [TestMethod]
    public async Task Test_ProfileEndpoints_DoNotShareProfilesBetweenUsers()
    {
        using var factory = new ApiFactory();
        using var firstClient = await CreateAuthenticatedClient(factory);
        using var secondClient = await CreateAuthenticatedClient(factory);

        var create = await firstClient.PutAsJsonAsync("/api/profile",
            new { age = 30, sex = 0, heightCm = 180.0, weightKg = 80.0 });
        Assert.AreEqual(HttpStatusCode.OK, create.StatusCode);

        var secondUserProfile = await secondClient.GetAsync("/api/profile");

        Assert.AreEqual(HttpStatusCode.NotFound, secondUserProfile.StatusCode);
    }
}
