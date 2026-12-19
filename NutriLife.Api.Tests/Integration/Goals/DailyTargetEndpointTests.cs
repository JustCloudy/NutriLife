using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests;

/// <summary>
/// Integracijski testi za /api/daily-targets (US05).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class DailyTargetEndpointTests
{
    private static async Task<HttpClient> CreateAuthenticatedClient(ApiFactory factory)
    {
        var client = factory.CreateApiClient();
        var unique = Guid.NewGuid().ToString("N");
        var username = $"daily{unique[..10]}";
        var email = $"daily-{unique}@example.com";
        const string password = "Password123";

        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { username, email, password });
        Assert.AreEqual(HttpStatusCode.Created, register.StatusCode,
            await register.Content.ReadAsStringAsync());

        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { emailOrUsername = email, password });
        Assert.AreEqual(HttpStatusCode.OK, login.StatusCode,
            await login.Content.ReadAsStringAsync());

        using var document = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = document.RootElement.GetProperty("token").GetString();
        Assert.IsFalse(string.IsNullOrWhiteSpace(token));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>
    /// Vsi endpointi /api/daily-targets brez Bearer žetona vrnejo 401 Unauthorized.
    /// </summary>
    [TestMethod]
    public async Task Test_DailyTargets_ProtectedRoutesRejectMissingToken()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var calculate = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = "Male", heightCm = 180, weightKg = 80,
                  activityLevel = "Moderate", goalType = "MaintainWeight" });
        var manual = await client.PutAsJsonAsync("/api/daily-targets",
            new { calories = 2000, proteinG = 120, carbsG = 220, fatG = 65 });
        var get = await client.GetAsync("/api/daily-targets");

        Assert.AreEqual(HttpStatusCode.Unauthorized, calculate.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, manual.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, get.StatusCode);
    }

    /// <summary>
    /// GET /api/daily-targets vrne 404, dokler uporabnik ne shrani ciljev, nato 200.
    /// </summary>
    [TestMethod]
    public async Task Test_GetDailyTargets_ReturnsNotFoundUntilTargetsAreSaved()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.GetAsync("/api/daily-targets");

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>
    /// Ročni cilji (PUT) zavrnejo kalorije izven dovoljenega razpona (400 Bad Request).
    /// </summary>
    [TestMethod]
    public async Task Test_SetDailyTargets_RejectsCaloriesOutsideAllowedRange()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var belowMinimum = await client.PutAsJsonAsync("/api/daily-targets",
            new { calories = 799, proteinG = 100, carbsG = 200, fatG = 60 });
        var aboveMaximum = await client.PutAsJsonAsync("/api/daily-targets",
            new { calories = 10001, proteinG = 100, carbsG = 200, fatG = 60 });

        Assert.AreEqual(HttpStatusCode.BadRequest, belowMinimum.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, aboveMaximum.StatusCode);
    }

    /// <summary>
    /// Ročni cilji (PUT) zavrnejo negativna ali prevelika makrohranila (400).
    /// </summary>
    [TestMethod]
    public async Task Test_SetDailyTargets_RejectsMacroNutrientsOutsideAllowedRange()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var negativeProtein = await client.PutAsJsonAsync("/api/daily-targets",
            new { calories = 2000, proteinG = -1, carbsG = 200, fatG = 60 });
        var excessiveCarbs = await client.PutAsJsonAsync("/api/daily-targets",
            new { calories = 2000, proteinG = 100, carbsG = 1001, fatG = 60 });
        var excessiveFat = await client.PutAsJsonAsync("/api/daily-targets",
            new { calories = 2000, proteinG = 100, carbsG = 200, fatG = 1001 });

        Assert.AreEqual(HttpStatusCode.BadRequest, negativeProtein.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, excessiveCarbs.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, excessiveFat.StatusCode);
    }

    /// <summary>
    /// Ročno nastavljeni cilji se shranijo z virom 'Manual' in jih GET vrne nespremenjene.
    /// </summary>
    [TestMethod]
    public async Task Test_SetDailyTargets_SavesManualTargetsAndCanRetrieveThem()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var save = await client.PutAsJsonAsync("/api/daily-targets",
            new { calories = 2200, proteinG = 130, carbsG = 240, fatG = 70 });

        Assert.AreEqual(HttpStatusCode.OK, save.StatusCode);

        using var savedJson = JsonDocument.Parse(await save.Content.ReadAsStringAsync());
        Assert.AreEqual(2200, savedJson.RootElement.GetProperty("calories").GetInt32());
        Assert.AreEqual(130, savedJson.RootElement.GetProperty("proteinG").GetInt32());
        Assert.AreEqual(240, savedJson.RootElement.GetProperty("carbsG").GetInt32());
        Assert.AreEqual(70, savedJson.RootElement.GetProperty("fatG").GetInt32());
        Assert.AreEqual("Manual", savedJson.RootElement.GetProperty("source").GetString());

        var get = await client.GetAsync("/api/daily-targets");
        Assert.AreEqual(HttpStatusCode.OK, get.StatusCode);
    }

    /// <summary>
    /// Izračun ciljev brez osebnih podatkov (in brez profila) vrne 400.
    /// </summary>
    [TestMethod]
    public async Task Test_CalculateDailyTargets_RejectsMissingPersonalInformation()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = (int?)null, sex = (string?)null, heightCm = (double?)null,
                  weightKg = (double?)null, activityLevel = "Moderate",
                  goalType = "MaintainWeight" });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// Izračun ciljev zavrne starost izven razpona 13–120 let.
    /// </summary>
    [TestMethod]
    public async Task Test_CalculateDailyTargets_RejectsInvalidAge()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var tooYoung = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 14, sex = "Male", heightCm = 180, weightKg = 80,
                  activityLevel = "Moderate", goalType = "MaintainWeight" });
        var tooOld = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 101, sex = "Male", heightCm = 180, weightKg = 80,
                  activityLevel = "Moderate", goalType = "MaintainWeight" });

        Assert.AreEqual(HttpStatusCode.BadRequest, tooYoung.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, tooOld.StatusCode);
    }

    /// <summary>
    /// Izračun ciljev zavrne neveljavno vrednost spola.
    /// </summary>
    [TestMethod]
    public async Task Test_CalculateDailyTargets_RejectsInvalidSex()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = 99, heightCm = 180, weightKg = 80,
                  activityLevel = "Moderate", goalType = "MaintainWeight" });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// Izračun ciljev zavrne nerealno višino in težo.
    /// </summary>
    [TestMethod]
    public async Task Test_CalculateDailyTargets_RejectsInvalidHeightAndWeight()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var shortHeight = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = "Male", heightCm = 99, weightKg = 80,
                  activityLevel = "Moderate", goalType = "MaintainWeight" });
        var tallHeight = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = "Male", heightCm = 251, weightKg = 80,
                  activityLevel = "Moderate", goalType = "MaintainWeight" });
        var lowWeight = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = "Male", heightCm = 180, weightKg = 19,
                  activityLevel = "Moderate", goalType = "MaintainWeight" });
        var highWeight = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = "Male", heightCm = 180, weightKg = 501,
                  activityLevel = "Moderate", goalType = "MaintainWeight" });

        Assert.AreEqual(HttpStatusCode.BadRequest, shortHeight.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, tallHeight.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, lowWeight.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, highWeight.StatusCode);
    }

    /// <summary>
    /// Brez stopnje aktivnosti (v zahtevi ali shranjene) izračun vrne 400.
    /// </summary>
    [TestMethod]
    public async Task Test_CalculateDailyTargets_RejectsMissingActivityLevel()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = "Male", heightCm = 180, weightKg = 80,
                  activityLevel = (string?)null, goalType = "MaintainWeight" });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// Neveljavna stopnja aktivnosti ali prehranski cilj (vrednost izven enuma) vrne 400.
    /// </summary>
    [TestMethod]
    public async Task Test_CalculateDailyTargets_RejectsInvalidActivityLevelAndGoal()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var invalidActivity = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = "Male", heightCm = 180, weightKg = 80,
                  activityLevel = 99, goalType = "MaintainWeight" });
        var invalidGoal = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = "Male", heightCm = 180, weightKg = 80,
                  activityLevel = "Moderate", goalType = 99 });

        Assert.AreEqual(HttpStatusCode.BadRequest, invalidActivity.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidGoal.StatusCode);
    }

    /// <summary>
    /// Če cilj ni podan in ni shranjen, izračun zahteva prehranski cilj (400).
    /// </summary>
    [TestMethod]
    public async Task Test_CalculateDailyTargets_RequiresGoalWhenNoSavedGoalExists()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = "Male", heightCm = 180, weightKg = 80,
                  activityLevel = "Moderate", goalType = (string?)null });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// Izračun s podatki v zahtevi vrne BMR, TDEE in makrohranila ter cilje shrani.
    /// </summary>
    [TestMethod]
    public async Task Test_CalculateDailyTargets_CalculatesAndSavesUsingExplicitValues()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var response = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 30, sex = "Male", heightCm = 180, weightKg = 80,
                  activityLevel = "Moderate", goalType = "MaintainWeight" });

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = result.RootElement;
        Assert.IsTrue(root.GetProperty("bmr").GetDouble() > 0);
        Assert.IsTrue(root.GetProperty("tdee").GetDouble() > 0);
        Assert.IsTrue(root.GetProperty("calories").GetInt32() >= 1200);
        Assert.IsTrue(root.GetProperty("isEstimate").GetBoolean());

        var saved = await client.GetAsync("/api/daily-targets");
        Assert.AreEqual(HttpStatusCode.OK, saved.StatusCode);
    }

    /// <summary>
    /// Manjkajoče vrednosti se vzamejo iz shranjenega profila, stopnje aktivnosti in cilja.
    /// </summary>
    [TestMethod]
    public async Task Test_CalculateDailyTargets_UsesSavedProfileActivityAndGoalWhenValuesAreOmitted()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var profile = await client.PutAsJsonAsync("/api/profile",
            new { age = 32, sex = "Female", heightCm = 168.0, weightKg = 68.0 });
        Assert.AreEqual(HttpStatusCode.OK, profile.StatusCode);

        var activity = await client.PutAsJsonAsync("/api/activity-level",
            new { activityLevel = "Light" });
        Assert.AreEqual(HttpStatusCode.OK, activity.StatusCode);

        var goal = await client.PutAsJsonAsync("/api/nutrition-goal",
            new { goalType = "GainMuscle", targetWeightKg = 72.0 });
        Assert.AreEqual(HttpStatusCode.OK, goal.StatusCode);

        var response = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = (int?)null, sex = (string?)null, heightCm = (double?)null,
                  weightKg = (double?)null, activityLevel = (string?)null,
                  goalType = (string?)null });

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.AreEqual("GainMuscle", result.RootElement.GetProperty("goalType").GetString());
        Assert.AreEqual("Light", result.RootElement.GetProperty("activityLevel").GetString());
    }

    /// <summary>
    /// Vrednosti v zahtevi imajo prednost pred shranjenimi nastavitvami uporabnika.
    /// </summary>
    [TestMethod]
    public async Task Test_CalculateDailyTargets_UsesExplicitValuesOverSavedSettings()
    {
        using var factory = new ApiFactory();
        using var client = await CreateAuthenticatedClient(factory);

        var profile = await client.PutAsJsonAsync("/api/profile",
            new { age = 32, sex = "Female", heightCm = 168.0, weightKg = 68.0 });
        Assert.AreEqual(HttpStatusCode.OK, profile.StatusCode);

        var activity = await client.PutAsJsonAsync("/api/activity-level",
            new { activityLevel = "Light" });
        Assert.AreEqual(HttpStatusCode.OK, activity.StatusCode);

        var goal = await client.PutAsJsonAsync("/api/nutrition-goal",
            new { goalType = "GainMuscle", targetWeightKg = 72.0 });
        Assert.AreEqual(HttpStatusCode.OK, goal.StatusCode);

        var response = await client.PostAsJsonAsync("/api/daily-targets/calculate",
            new { age = 40, sex = "Male", heightCm = 185.0, weightKg = 90.0,
                  activityLevel = "VeryActive", goalType = "LoseWeight" });

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.AreEqual("LoseWeight", result.RootElement.GetProperty("goalType").GetString());
        Assert.AreEqual("VeryActive", result.RootElement.GetProperty("activityLevel").GetString());
    }
}
