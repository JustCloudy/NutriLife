using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests.Integration;

/// <summary>
/// Integracijski testi za profil, stopnjo aktivnosti in prehranske omejitve (US03, US06, US31, US33).
/// </summary>
[TestClass]
public sealed class ProfileIntegrationTests
{
    /// <summary>
    /// Profil (US03, US31): 404, validacija vsakega polja, PUT, PATCH in GET.
    /// </summary>
    [TestMethod]
    public async Task Test_Profile_SetUpdateAndGet()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/profile";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Get, url, token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Patch, url, token, new { age = 30 });

        // PUT: manjkajoca polja in posamezne napake
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token, new { age = 30 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token,
            new { age = 10, sex = "Male", heightCm = 180, weightKg = 80 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token,
            new { age = 30, sex = 5, heightCm = 180, weightKg = 80 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token,
            new { age = 30, sex = "Male", heightCm = 50, weightKg = 80 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token,
            new { age = 30, sex = "Male", heightCm = 180, weightKg = 10 });

        var saved = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, url, token,
            new { age = 30, sex = "Male", heightCm = 180, weightKg = 80 });
        Assert.AreEqual(30, saved!.Value.GetProperty("age").GetInt32());

        // PATCH
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Patch, url, token, new { });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Patch, url, token, new { age = 200 });
        var patched = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Patch, url, token, new { weightKg = 78.5 });
        Assert.AreEqual(78.5, patched!.Value.GetProperty("weightKg").GetDouble(), 0.01);
        Assert.AreEqual(30, patched.Value.GetProperty("age").GetInt32());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);
    }

    /// <summary>
    /// Stopnja aktivnosti (US33): 404, validacija, nastavitev s faktorjem 1,55, možnosti in brisanje.
    /// </summary>
    [TestMethod]
    public async Task Test_ActivityLevel_SetGetDeleteAndOptions()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/activity-level";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Get, url, token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Delete, url, token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token, new { });

        var saved = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, url, token,
            new { activityLevel = "Moderate" });
        Assert.AreEqual(1.55, saved!.Value.GetProperty("factor").GetDouble(), 0.001);

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);

        var options = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url + "/options", token);
        Assert.AreEqual(4, options!.Value.GetArrayLength());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NoContent, HttpMethod.Delete, url, token);
    }

    /// <summary>
    /// Izračun brez podatkov v zahtevi uporabi profil, stopnjo aktivnosti in shranjen cilj.
    /// </summary>
    [TestMethod]
    public async Task Test_DailyTargets_UseProfileLevelAndSavedGoal()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Get, "/api/daily-targets", token);

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, "/api/profile", token,
            new { age = 25, sex = "Female", heightCm = 165, weightKg = 60 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, "/api/activity-level", token,
            new { activityLevel = "Sedentary" });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, "/api/nutrition-goal", token,
            new { goalType = "MaintainWeight" });

        var result = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Post,
            "/api/daily-targets/calculate", token, new { });
        Assert.AreEqual("MaintainWeight", result!.Value.GetProperty("goalType").GetString());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/daily-targets", token);
    }

    /// <summary>
    /// Prehranske omejitve (US06): 404, validacija, PUT, PATCH, GET in DELETE.
    /// </summary>
    [TestMethod]
    public async Task Test_DietaryRestrictions_FullFlow()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/dietary-restrictions";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Get, url, token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Delete, url, token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Patch, url, token,
            new { notes = "test" });

        // Napake v seznamih in opombi
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token,
            new { allergies = new[] { " " } });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token,
            new { intolerances = new[] { "" } });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token,
            new { dietaryPreferences = new[] { " " } });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, url, token,
            new { notes = new string('x', 501) });

        // Prazen PUT (seznami so null)
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, url, token, new { });

        var saved = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, url, token,
            new { allergies = new[] { "Mleko", "mleko" }, intolerances = new[] { "laktoza" }, dietaryPreferences = new[] { "vegetarijansko" }, notes = "  " });
        Assert.AreEqual(1, saved!.Value.GetProperty("allergies").GetArrayLength());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Patch, url, token, new { });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Patch, url, token,
            new { allergies = new[] { "" } });

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Patch, url, token,
            new { allergies = new[] { "arašidi" }, intolerances = new[] { "gluten" }, dietaryPreferences = new[] { "vegan" }, notes = "opomba" });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Patch, url, token,
            new { notes = "samo opomba" });

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NoContent, HttpMethod.Delete, url, token);
    }
}
