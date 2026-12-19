using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests.Integration;

/// <summary>
/// Integracijski testi za nakupovalni seznam, recept na seznam in cene (US20, US21, US26).
/// </summary>
[TestClass]
public sealed class ShoppingIntegrationTests
{
    private const string Monday = "2026-12-07";

    /// <summary>
    /// Nakupovalni seznam (US20): validacija, dodajanje, sprememba, kupljeno in brisanje.
    /// </summary>
    [TestMethod]
    public async Task Test_Shopping_FullFlow()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/shopping";

        var empty = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);
        Assert.AreEqual(0, empty!.Value.GetArrayLength());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, new { quantity = 1 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, new { name = new string('n', 101), quantity = 1 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, new { name = "Mleko", quantity = 0 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, new { name = "Mleko", quantity = 1, unit = new string('u', 21) });

        var created = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, url, token,
            new { name = " Mleko ", quantity = 2, unit = " l " });
        var id = created!.Value.GetProperty("id").GetString();

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Put, $"{url}/{id}", token, new { quantity = 1 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Put, $"{url}/{Guid.NewGuid()}", token, new { name = "Kruh", quantity = 1 });
        var updated = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, $"{url}/{id}", token,
            new { name = "Mleko", quantity = 3, unit = "l" });
        Assert.AreEqual(3m, updated!.Value.GetProperty("quantity").GetDecimal());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Patch, $"{url}/{Guid.NewGuid()}/purchased?isPurchased=true", token);
        var purchased = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Patch, $"{url}/{id}/purchased?isPurchased=true", token);
        Assert.IsTrue(purchased!.Value.GetProperty("isPurchased").GetBoolean());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NoContent, HttpMethod.Delete, $"{url}/{id}", token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Delete, $"{url}/{id}", token);
    }

    /// <summary>
    /// Recept na nakupovalni seznam (US21): validacija, recept in celoten načrt obrokov.
    /// </summary>
    [TestMethod]
    public async Task Test_RecipeToShoppingList_RecipeAndMealPlan()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/shopping/from-recipe", token, new { });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/shopping/from-recipe", token,
            new { recipeId = "overnight-oats", servings = 0 });
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Post, "/api/shopping/from-recipe", token,
            new { recipeId = "neobstaja" });

        var fromRecipe = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Post, "/api/shopping/from-recipe", token,
            new { recipeId = "overnight-oats", servings = 2 });
        Assert.AreEqual(3, fromRecipe!.Value.GetProperty("added").GetArrayLength());

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, "/api/meal-plan", token,
            new { date = Monday, mealType = "Breakfast", recipeId = "overnight-oats" });

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post,
            $"/api/shopping/from-meal-plan?from=2026-12-10&to={Monday}", token);
        var fromPlan = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Post,
            $"/api/shopping/from-meal-plan?from={Monday}", token);
        Assert.AreEqual(3, fromPlan!.Value.GetProperty("updated").GetArrayLength());
    }

    /// <summary>
    /// Cene (US26): primerjava izdelkov, akcije in ocena stroška seznama.
    /// </summary>
    [TestMethod]
    public async Task Test_Prices_ProductsOffersAndShoppingList()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);

        var products = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/prices/products");
        Assert.AreEqual(6, products!.Value.GetProperty("products").GetArrayLength());
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/prices/products?date=2026-12-07");

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Get, "/api/prices/products/neobstaja");
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/prices/products/milk");

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/prices/offers");

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, "/api/shopping", token,
            new { name = "Banana", quantity = 1, unit = "kg" });
        var estimate = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/prices/shopping-list", token);
        Assert.AreEqual(1, estimate!.Value.GetProperty("estimate").GetProperty("pricedItems").GetInt32());
    }
}
