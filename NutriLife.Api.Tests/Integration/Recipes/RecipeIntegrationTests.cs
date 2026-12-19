using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests.Integration;

/// <summary>
/// Integracijski testi za priporočila, recepte iz sestavin in načrt obrokov (US16, US18, US19, US36).
/// </summary>
[TestClass]
public sealed class RecipeIntegrationTests
{
    private const string Monday = "2026-12-07";

    /// <summary>
    /// Priporočila (US16): privzeti, shranjen in podan cilj ter izločanje alergenov.
    /// </summary>
    [TestMethod]
    public async Task Test_RecommendedRecipes_GoalRestrictionsAndValidation()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/recipes/recommended";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Get, $"{url}?goal=9", token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Get, $"{url}?limit=0", token);

        var byDefault = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);
        Assert.AreEqual("default", byDefault!.Value.GetProperty("goalSource").GetString());
        Assert.AreEqual(2, byDefault.Value.GetProperty("recommendations").GetArrayLength());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, "/api/nutrition-goal", token, new { goalType = "GainMuscle" });
        var saved = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);
        Assert.AreEqual("saved", saved!.Value.GetProperty("goalSource").GetString());
        Assert.AreEqual("chicken-rice", saved.Value.GetProperty("recommendations")[0].GetProperty("recipeId").GetString());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, "/api/dietary-restrictions", token,
            new { allergies = new[] { "mleko" } });
        var query = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}?goal=LoseWeight&limit=1", token);
        Assert.AreEqual("query", query!.Value.GetProperty("goalSource").GetString());
        Assert.AreEqual("chicken-rice", query.Value.GetProperty("recommendations")[0].GetProperty("recipeId").GetString());
    }

    /// <summary>
    /// Recepti iz sestavin doma (US18): brez prijave, z omejitvami in brez upoštevanja omejitev.
    /// </summary>
    [TestMethod]
    public async Task Test_RecipesByIngredients_AnonymousAndWithRestrictions()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/recipes/by-ingredients";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, body: new { ingredients = Array.Empty<string>() });

        var anonymous = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Post, url,
            body: new { ingredients = new[] { "banana", "riž" } });
        Assert.AreEqual(2, anonymous!.Value.GetProperty("recipes").GetArrayLength());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, "/api/dietary-restrictions", token,
            new { intolerances = new[] { "laktoza" } });

        var restricted = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Post, url, token,
            new { ingredients = new[] { "banana", "riž" } });
        Assert.AreEqual(1, restricted!.Value.GetProperty("recipes").GetArrayLength());

        var ignored = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Post, url, token,
            new { ingredients = new[] { "banana", "riž" }, respectRestrictions = false, maxMissing = 2 });
        Assert.AreEqual(2, ignored!.Value.GetProperty("recipes").GetArrayLength());
    }

    /// <summary>
    /// Načrt obrokov (US19, US36): dodajanje, tedenski pregled, sprememba, hranila načrta in brisanje.
    /// </summary>
    [TestMethod]
    public async Task Test_MealPlan_FullFlowAndNutrition()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/meal-plan";

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, new { });
        var created = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, url, token,
            new { date = Monday, mealType = "Lunch", recipeId = "chicken-rice", servings = 2 });
        Assert.AreEqual(771m, created!.Value.GetProperty("nutrition").GetProperty("calories").GetDecimal());
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, url, token,
            new { date = Monday, mealType = "Breakfast", recipeId = "overnight-oats" });
        var id = created.Value.GetProperty("id").GetString();

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Get, $"{url}?from=2026-12-10&to={Monday}", token);
        var week = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}?from={Monday}", token);
        Assert.AreEqual(7, week!.Value.GetProperty("days").GetArrayLength());
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, $"{url}/{id}", token, new { });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Put, $"{url}/{Guid.NewGuid()}", token,
            new { date = Monday, mealType = "Dinner", recipeId = "overnight-oats" });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, $"{url}/{id}", token,
            new { date = Monday, mealType = "Dinner", recipeId = "chicken-rice", servings = 2 });

        // US36
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Get, $"{url}/nutrition?from=2026-12-01&to=2027-02-01", token);
        var nutrition = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}/nutrition?from={Monday}&to=2026-12-13", token);
        Assert.AreEqual(1128.2m, nutrition!.Value.GetProperty("nutrition").GetProperty("total").GetProperty("calories").GetDecimal());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NoContent, HttpMethod.Delete, $"{url}/{id}", token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Delete, $"{url}/{id}", token);
    }
}
