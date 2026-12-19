using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests.Integration;

/// <summary>
/// Integracijski testi za registracijo, prijavo, /me in odjavo (US01, US02).
/// </summary>
[TestClass]
public sealed class AuthIntegrationTests
{
    /// <summary>
    /// Registracija (US01): prekratko ime, neveljaven e-naslov, kratko geslo in podvojen uporabnik.
    /// </summary>
    [TestMethod]
    public async Task Test_Register_ValidatesInputAndRejectsDuplicates()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        const string url = "/api/auth/register";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url,
            body: new { username = "ab", email = "ana@test.si", password = "geslo123" });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url,
            body: new { username = "ana", email = "ni-email", password = "geslo123" });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url,
            body: new { username = "ana", email = "ana@test.si", password = "123" });

        var created = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, url,
            body: new { username = "ana", email = "ANA@test.si", password = "geslo123" });
        Assert.AreEqual("ana@test.si", created!.Value.GetProperty("email").GetString());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Conflict, HttpMethod.Post, url,
            body: new { username = "ANA", email = "drug@test.si", password = "geslo123" });
    }

    /// <summary>
    /// Prijava (US02): prazni podatki, neznan uporabnik, napačno geslo in uspešna prijava.
    /// </summary>
    [TestMethod]
    public async Task Test_Login_HandlesMissingUnknownAndWrongPassword()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        const string url = "/api/auth/login";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, "/api/auth/register",
            body: new { username = "miha", email = "miha@test.si", password = "geslo123" });

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url,
            body: new { emailOrUsername = "", password = "" });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Unauthorized, HttpMethod.Post, url,
            body: new { emailOrUsername = "neznan", password = "geslo123" });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Unauthorized, HttpMethod.Post, url,
            body: new { emailOrUsername = "miha", password = "napacno" });

        var ok = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Post, url,
            body: new { emailOrUsername = "miha@test.si", password = "geslo123" });
        Assert.IsFalse(string.IsNullOrEmpty(ok!.Value.GetProperty("token").GetString()));
    }

    /// <summary>
    /// /me in odjava: brez žetona, neznan žeton, žeton brez predpone Bearer in neveljaven žeton po odjavi.
    /// </summary>
    [TestMethod]
    public async Task Test_MeAndLogout_UseBearerToken()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);

        // Brez glave in z neznanim zetonom
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Unauthorized, HttpMethod.Get, "/api/auth/me");
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Unauthorized, HttpMethod.Get, "/api/auth/me", "neznan");
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/auth/me", token);

        // Zeton brez predpone "Bearer "
        using (var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me"))
        {
            request.Headers.TryAddWithoutValidation("Authorization", token);
            var response = await client.SendAsync(request);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        }

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/auth/logout");
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Unauthorized, HttpMethod.Post, "/api/auth/logout", "neznan");
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Post, "/api/auth/logout", token);

        // Po odjavi zeton ne velja vec
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Unauthorized, HttpMethod.Get, "/api/auth/me", token);
    }
}
