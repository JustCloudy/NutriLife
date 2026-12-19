using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NutriLife.Api;

namespace NutriLife.Api.Tests;

/// <summary>
/// Integracijski testi za prvotne funkcije (izdelki, recepti, priljubljeni, preostala hranila).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class NutriLifeFeatureTests
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    /// <summary>
    /// Predlogin endpoint /weatherforecast deluje, v razvojnem okolju je dostopen tudi OpenAPI dokument.
    /// </summary>
    [TestMethod]
    public async Task Test_WeatherForecast_RemainsAvailableAndOpenApiIsAvailableInDevelopment()
    {
        using (var productionFactory = new ApiFactory())
        using (var productionClient = productionFactory.CreateApiClient())
        {
            var response = await productionClient.GetAsync("/weatherforecast");
            var forecasts = await response.Content.ReadFromJsonAsync<List<JsonElement>>(JsonOptions);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.AreEqual(5, forecasts?.Count);
            Assert.IsTrue(forecasts!.All(item => item.TryGetProperty("temperatureF", out _)));
        }

        using var developmentFactory = new ApiFactory("Development");
        using var developmentClient = developmentFactory.CreateApiClient();
        var openApiResponse = await developmentClient.GetAsync("/openapi/v1.json");
        Assert.AreEqual(HttpStatusCode.OK, openApiResponse.StatusCode);
        StringAssert.Contains(await openApiResponse.Content.ReadAsStringAsync(), "openapi");
    }

    /// <summary>
    /// Seznam izdelkov vrne hranilne vrednosti, neobstoječ izdelek pa 404.
    /// </summary>
    [TestMethod]
    public async Task Test_GetProducts_ReturnsNutritionAndHandlesMissingProduct()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var products = await client.GetFromJsonAsync<List<Product>>("/api/products", JsonOptions);
        Assert.IsNotNull(products);
        Assert.AreEqual(6, products.Count);

        var response = await client.GetAsync("/api/products/oats");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var product = await response.Content.ReadFromJsonAsync<Product>(JsonOptions);
        Assert.IsNotNull(product);
        Assert.AreEqual("Ovseni kosmiči", product.Name);
        Assert.AreEqual(389m, product.Per100Grams.Calories);

        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/products/unknown")).StatusCode);
    }

    /// <summary>
    /// Prehranski cilj (stari API) se preveri, shrani in vrne.
    /// </summary>
    [TestMethod]
    public async Task Test_SetGoal_ValidatesStoresAndReturnsGoal()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/users/tilen/goal")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.PutAsJsonAsync("/api/users/tilen/goal", new GoalRequest(DietaryGoal.MaintainWeight), JsonOptions)).StatusCode);

        var goalResponse = await client.GetAsync("/api/users/tilen/goal");
        var goal = await goalResponse.Content.ReadFromJsonAsync<UserGoal>(JsonOptions);
        Assert.AreEqual(HttpStatusCode.OK, goalResponse.StatusCode);
        Assert.AreEqual(DietaryGoal.MaintainWeight, goal?.Goal);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/users/tilen/goal", new GoalRequest((DietaryGoal)99), JsonOptions)).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/users/%20/goal", new GoalRequest(DietaryGoal.LoseWeight), JsonOptions)).StatusCode);
    }

    /// <summary>
    /// Iskanje receptov filtrira po imenu, sestavini in prehranski omejitvi (US14).
    /// </summary>
    [TestMethod]
    public async Task Test_SearchRecipes_FiltersByNameIngredientAndRestriction()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var all = await client.GetFromJsonAsync<List<Recipe>>("/api/recipes", JsonOptions);
        Assert.AreEqual(2, all?.Count);

        var byName = await client.GetFromJsonAsync<List<Recipe>>("/api/recipes?q=ovsena", JsonOptions);
        Assert.AreEqual("overnight-oats", byName?.Single().Id);

        var byIngredient = await client.GetFromJsonAsync<List<Recipe>>("/api/recipes?ingredient=BANANA", JsonOptions);
        Assert.AreEqual("overnight-oats", byIngredient?.Single().Id);

        var byRestriction = await client.GetFromJsonAsync<List<Recipe>>("/api/recipes?restriction=gluten-free", JsonOptions);
        Assert.AreEqual("chicken-rice", byRestriction?.Single().Id);

        var combined = await client.GetFromJsonAsync<List<Recipe>>(
            "/api/recipes?q=pi%C5%A1%C4%8Danec&ingredient=ri%C5%BE&restriction=gluten-free", JsonOptions);
        Assert.AreEqual("chicken-rice", combined?.Single().Id);

        var noMatches = await client.GetFromJsonAsync<List<Recipe>>("/api/recipes?q=does-not-exist", JsonOptions);
        Assert.AreEqual(0, noMatches?.Count);
    }

    /// <summary>
    /// Podrobnosti recepta in hranilne vrednosti za izbrano število porcij (US15, US30).
    /// </summary>
    [TestMethod]
    public async Task Test_GetRecipe_ReturnsDetailsAndNutritionForServings()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var recipeResponse = await client.GetAsync("/api/recipes/overnight-oats");
        var recipe = await recipeResponse.Content.ReadFromJsonAsync<Recipe>(JsonOptions);
        Assert.AreEqual(HttpStatusCode.OK, recipeResponse.StatusCode);
        Assert.AreEqual("Ovsena kaša z banano", recipe?.Name);
        Assert.AreEqual(3, recipe?.Ingredients.Count);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/recipes/missing")).StatusCode);

        var nutritionResponse = await client.GetAsync("/api/recipes/chicken-rice/nutrition?servings=2");
        var nutrition = await nutritionResponse.Content.ReadFromJsonAsync<NutritionWithServing>(JsonOptions);
        Assert.AreEqual(HttpStatusCode.OK, nutritionResponse.StatusCode);
        Assert.AreEqual(2, nutrition?.Servings);
        Assert.IsTrue(nutrition?.PerServing.Calories > 0);
        Assert.AreEqual(2m, nutrition?.WholeRecipe.ProteinGrams / nutrition?.PerServing.ProteinGrams);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/recipes/chicken-rice/nutrition?servings=0")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.GetAsync("/api/recipes/missing/nutrition?servings=1")).StatusCode);
    }

    /// <summary>
    /// Recept se doda med priljubljene, prikaže na seznamu in odstrani (US17).
    /// </summary>
    [TestMethod]
    public async Task Test_Favorites_AddListAndRemoveRecipe()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        const string favoritesUrl = "/api/users/tilen/favorites";
        var empty = await client.GetFromJsonAsync<List<Recipe>>(favoritesUrl, JsonOptions);
        Assert.AreEqual(0, empty?.Count);

        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.PutAsync($"{favoritesUrl}/overnight-oats", null)).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.PutAsync($"{favoritesUrl}/overnight-oats", null)).StatusCode);

        var favorites = await client.GetFromJsonAsync<List<Recipe>>(favoritesUrl, JsonOptions);
        Assert.AreEqual("overnight-oats", favorites?.Single().Id);

        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.DeleteAsync($"{favoritesUrl}/overnight-oats")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.DeleteAsync($"{favoritesUrl}/overnight-oats")).StatusCode);
        Assert.AreEqual(0, (await client.GetFromJsonAsync<List<Recipe>>(favoritesUrl, JsonOptions))?.Count);

        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.PutAsync($"{favoritesUrl}/missing", null)).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.DeleteAsync($"{favoritesUrl}/missing")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.PutAsync("/api/users/%20/favorites/overnight-oats", null)).StatusCode);
    }

    /// <summary>
    /// Preostale kalorije in hranila se izračunajo iz dnevnega cilja in vnosa za izbrani dan (US11).
    /// </summary>
    [TestMethod]
    public async Task Test_RemainingNutrition_UsesDailyTargetAndDatedIntake()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();
        const string date = "2026-11-29";

        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/users/tilen/remaining-nutrition?date={date}")).StatusCode);

        var target = new Nutrition(2000, 100, 250, 70);
        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/users/tilen/daily-target", new TargetRequest(new Nutrition(-1, 0, 0, 0)), JsonOptions)).StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent,
            (await client.PutAsJsonAsync("/api/users/tilen/daily-target", new TargetRequest(target), JsonOptions)).StatusCode);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/users/tilen/intake", new IntakeRequest("oats", DateOnly.Parse(date), 0), JsonOptions)).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync("/api/users/tilen/intake", new IntakeRequest("missing", DateOnly.Parse(date), 50), JsonOptions)).StatusCode);

        var intakeResponse = await client.PostAsJsonAsync(
            "/api/users/tilen/intake", new IntakeRequest("oats", DateOnly.Parse(date), 50), JsonOptions);
        Assert.AreEqual(HttpStatusCode.Created, intakeResponse.StatusCode);

        var anotherDayResponse = await client.GetAsync("/api/users/tilen/remaining-nutrition?date=2026-11-28");
        var anotherDay = await anotherDayResponse.Content.ReadFromJsonAsync<RemainingNutrition>(JsonOptions);
        Assert.AreEqual(HttpStatusCode.OK, anotherDayResponse.StatusCode);
        Assert.AreEqual(0m, anotherDay?.Consumed.Calories);

        var response = await client.GetAsync($"/api/users/tilen/remaining-nutrition?date={date}");
        var remaining = await response.Content.ReadFromJsonAsync<RemainingNutrition>(JsonOptions);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual(194.5m, remaining?.Consumed.Calories);
        Assert.AreEqual(1805.5m, remaining?.Remaining.Calories);

        var exceededIntakeResponse = await client.PostAsJsonAsync(
            "/api/users/tilen/intake", new IntakeRequest("oats", DateOnly.Parse(date), 600), JsonOptions);
        Assert.AreEqual(HttpStatusCode.Created, exceededIntakeResponse.StatusCode);
        var exceeded = await client.GetFromJsonAsync<RemainingNutrition>(
            $"/api/users/tilen/remaining-nutrition?date={date}", JsonOptions);
        Assert.IsTrue(exceeded?.Remaining.Calories < 0);

        Assert.AreEqual(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/users/%20/intake", new IntakeRequest("oats", DateOnly.Parse(date), 10), JsonOptions)).StatusCode);
    }

    /// <summary>
    /// Shramba NutriLifeStore ohrani podatke v datoteki tudi po ponovnem zagonu.
    /// </summary>
    [TestMethod]
    public void Test_Store_PersistsUserChoicesAcrossInstances()
    {
        var directory = Path.Combine(Path.GetTempPath(), "NutriLife.Store.Tests", Guid.NewGuid().ToString("N"));
        var filePath = Path.Combine(directory, "nested", "nutrilife.json");

        try
        {
            var firstStore = new NutriLifeStore(filePath);
            Assert.IsTrue(firstStore.SetGoal("tilen", DietaryGoal.GainMuscle));
            Assert.IsTrue(firstStore.SetFavorite("tilen", "chicken-rice", favorite: true));
            Assert.IsTrue(firstStore.SetFavorite("tilen", "overnight-oats", favorite: true));
            Assert.IsNull(firstStore.GetRecipeNutrition("overnight-oats", 0));
            Assert.IsNull(firstStore.GetRecipeNutrition("missing", 1));
            Assert.IsNull(firstStore.AddIntake("tilen", new IntakeRequest("missing", DateOnly.FromDateTime(DateTime.Today), 50)));

            var secondStore = new NutriLifeStore(filePath);
            Assert.AreEqual(DietaryGoal.GainMuscle, secondStore.GetGoal("tilen")?.Goal);
            CollectionAssert.AreEqual(
                new[] { "overnight-oats", "chicken-rice" },
                secondStore.GetFavorites("tilen").Select(recipe => recipe.Id).ToArray());
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
