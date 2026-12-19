using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests.Integration;

/// <summary>
/// Integracijski testi za katalog živil, hranilne vrednosti, dnevnik in pretekle dni (US07–US12, US28).
/// </summary>
[TestClass]
public sealed class FoodIntegrationTests
{
    private const string Day = "2026-12-01";

    /// <summary>
    /// Katalog živil (US07): iskanje, podrobnosti, validacija in posodobitev obstoječega živila.
    /// </summary>
    [TestMethod]
    public async Task Test_Foods_SearchDetailsAndCreate()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var all = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/foods");
        Assert.AreEqual(10, all!.Value.GetProperty("count").GetInt32());

        var bananas = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get,
            "/api/foods?query=%20banana%20&category=Sadje");
        var banana = bananas!.Value.GetProperty("items")[0];
        var bananaId = banana.GetProperty("id").GetString();

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"/api/foods/{bananaId}");
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Get, $"/api/foods/{Guid.NewGuid()}");

        object Food(string? name = "Skuta", string? category = null, double? kcal = 98,
            double? protein = 11, double? carbs = 3.4, double? fat = 4.3) => new
        {
            name,
            category,
            caloriesPer100g = kcal,
            proteinGPer100g = protein,
            carbsGPer100g = carbs,
            fatGPer100g = fat
        };

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/foods", body: Food(name: "a"));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/foods", body: Food(name: new string('a', 121)));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/foods", body: Food(category: new string('c', 61)));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/foods", body: Food(kcal: null));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/foods", body: Food(protein: null));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/foods", body: Food(carbs: null));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, "/api/foods", body: Food(fat: null));

        var created = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, "/api/foods", body: Food());
        Assert.AreEqual("Splošno", created!.Value.GetProperty("category").GetString());

        // Isto ime posodobi obstojece zivilo
        var updated = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, "/api/foods",
            body: Food(name: "skuta", category: "  ", kcal: 100));
        Assert.AreEqual(created.Value.GetProperty("id").GetString(), updated!.Value.GetProperty("id").GetString());
    }

    /// <summary>
    /// Hranilne vrednosti (US28): količina 0, neznano živilo in preračun za 200 g.
    /// </summary>
    [TestMethod]
    public async Task Test_FoodNutrition_ValidatesQuantityAndId()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var foods = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/foods?query=banana");
        var id = foods!.Value.GetProperty("items")[0].GetProperty("id").GetString();

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Get, $"/api/food-nutrition/{id}?quantity=0");
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Get, $"/api/food-nutrition/{Guid.NewGuid()}?quantity=100");

        var result = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"/api/food-nutrition/{id}?quantity=200");
        Assert.AreEqual(178, result!.Value.GetProperty("nutritionForQuantity").GetProperty("calories").GetDouble(), 0.01);
    }

    /// <summary>
    /// Vnos v dnevnik zavrne vsako manjkajoče ali neveljavno polje.
    /// </summary>
    [TestMethod]
    public async Task Test_FoodLog_ValidationErrors()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/food-log";

        object Entry(double? quantity = 100, object? mealType = null, Guid? foodId = null, string? foodName = "Jogurt",
            double? kcal = 60, double? protein = 4, double? carbs = 5, double? fat = 3) => new
        {
            quantityGrams = quantity,
            mealType,
            foodId,
            foodName,
            caloriesPer100g = kcal,
            proteinGPer100g = protein,
            carbsGPer100g = carbs,
            fatGPer100g = fat
        };

        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Entry(quantity: null));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Entry(mealType: 9));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Entry(foodId: Guid.NewGuid()));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Entry(foodName: "a"));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Entry(kcal: null));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Entry(protein: null));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Entry(carbs: null));
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Post, url, token, Entry(fat: null));
    }

    /// <summary>
    /// Dnevnik (US08–US12): vnos iz kataloga in ročno, dnevnik, povzetek s cilji, zgodovina in brisanje.
    /// </summary>
    [TestMethod]
    public async Task Test_FoodLog_DiarySummaryHistoryAndDelete()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        var token = await ApiTestHelper.RegisterAndLoginAsync(client);
        const string url = "/api/food-log";

        // Brisanje, ko uporabnik se nima vnosov
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Delete, $"{url}/{Guid.NewGuid()}", token);

        var foods = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/foods?query=banana");
        var bananaId = foods!.Value.GetProperty("items")[0].GetProperty("id").GetGuid();

        // Zivilo iz kataloga
        var fromCatalog = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, url, token,
            new { foodId = bananaId, quantityGrams = 100, date = Day, mealType = "Breakfast" });
        Assert.AreEqual(89, fromCatalog!.Value.GetProperty("calories").GetDouble(), 0.01);

        // Lastno zivilo, shranjeno v katalog
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, url, token,
            new
            {
                foodName = "Domača juha",
                saveToCatalog = true,
                quantityGrams = 300,
                date = Day,
                mealType = "Lunch",
                caloriesPer100g = 40,
                proteinGPer100g = 2,
                carbsGPer100g = 5,
                fatGPer100g = 1
            });

        // Lastno zivilo brez shranjevanja, brez datuma in obroka (privzeto danes, Snack)
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.Created, HttpMethod.Post, url, token,
            new { foodName = "Piškot", category = "Sladko", quantityGrams = 30, caloriesPer100g = 450, proteinGPer100g = 6, carbsGPer100g = 60, fatGPer100g = 20 });

        var catalog = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, "/api/foods?query=domača");
        Assert.AreEqual(1, catalog!.Value.GetProperty("count").GetInt32());

        var all = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, url, token);
        Assert.AreEqual(3, all!.Value.GetProperty("count").GetInt32());

        var day = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}?date={Day}", token);
        Assert.AreEqual(2, day!.Value.GetProperty("count").GetInt32());

        var diary = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}/diary?date={Day}", token);
        Assert.AreEqual(209, diary!.Value.GetProperty("totalCalories").GetDouble(), 0.01);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}/diary", token);

        // Povzetek brez ciljev
        var summary = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}/summary?date={Day}", token);
        Assert.AreEqual(System.Text.Json.JsonValueKind.Null, summary!.Value.GetProperty("targets").ValueKind);

        // Povzetek s cilji (US11 - preostale kalorije)
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Put, "/api/daily-targets", token,
            new { calories = 2000, proteinG = 150, carbsG = 200, fatG = 60 });
        var withTargets = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}/summary", token);
        Assert.IsTrue(withTargets!.Value.GetProperty("targets").GetProperty("remainingCalories").GetDouble() > 0);

        // US12: pretekli dnevi
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.BadRequest, HttpMethod.Get,
            $"{url}/history?from=2026-12-05&to={Day}", token);
        var history = await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get,
            $"{url}/history?from=2026-11-29&to=2026-12-03&includeEntries=true&newestFirst=false", token);
        Assert.AreEqual(5, history!.Value.GetProperty("days").GetArrayLength());
        Assert.AreEqual(1, history.Value.GetProperty("daysWithEntries").GetInt32());
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.OK, HttpMethod.Get, $"{url}/history", token);

        // Brisanje: neobstojec vnos in obstojec vnos
        var entryId = fromCatalog.Value.GetProperty("id").GetString();
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NotFound, HttpMethod.Delete, $"{url}/{Guid.NewGuid()}", token);
        await ApiTestHelper.ExpectAsync(client, HttpStatusCode.NoContent, HttpMethod.Delete, $"{url}/{entryId}", token);
    }
}
