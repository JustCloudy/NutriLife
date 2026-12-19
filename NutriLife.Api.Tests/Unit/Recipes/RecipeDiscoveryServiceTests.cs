using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za RecipeDiscoveryService: priporočila (US16) in recepti iz sestavin doma (US18).
/// </summary>
[TestClass]
public class RecipeDiscoveryServiceTests
{
    private static UserDietaryRestrictions Restrictions(
        string[]? allergies = null,
        string[]? intolerances = null,
        string[]? preferences = null)
    {
        return new UserDietaryRestrictions(
            Guid.NewGuid(),
            allergies ?? Array.Empty<string>(),
            intolerances ?? Array.Empty<string>(),
            preferences ?? Array.Empty<string>(),
            null,
            DateTime.UtcNow);
    }

    // ---- US16 ----

    /// <summary>
    /// Pri hujšanju so na vrhu recepti z manj kalorijami na porcijo.
    /// </summary>
    [TestMethod]
    public void Test_Recommend_LoseWeight_PrefersFewerCalories()
    {
        var service = new RecipeDiscoveryService(NewFeatureTestHelpers.CreateStore());

        var result = service.Recommend(NutritionGoalType.LoseWeight, null, 2000, 5);

        Assert.AreEqual(2, result.Recommendations.Length);
        Assert.AreEqual("overnight-oats", result.Recommendations[0].RecipeId);
        Assert.IsNotNull(result.Recommendations[0].PercentOfDailyCalories);
    }

    /// <summary>
    /// Pri pridobivanju mišic so na vrhu recepti z več beljakovinami.
    /// </summary>
    [TestMethod]
    public void Test_Recommend_GainMuscle_PrefersMoreProtein()
    {
        var service = new RecipeDiscoveryService(NewFeatureTestHelpers.CreateStore());

        var result = service.Recommend(NutritionGoalType.GainMuscle, null, null, 5);

        Assert.AreEqual("chicken-rice", result.Recommendations[0].RecipeId);
        Assert.IsNull(result.Recommendations[0].PercentOfDailyCalories);
    }

    /// <summary>
    /// Pri vzdrževanju se upošteva omejitev števila priporočil.
    /// </summary>
    [TestMethod]
    public void Test_Recommend_Maintain_UsesLimit()
    {
        var service = new RecipeDiscoveryService(NewFeatureTestHelpers.CreateStore());

        var result = service.Recommend(NutritionGoalType.MaintainWeight, null, null, 1);

        Assert.AreEqual(1, result.Recommendations.Length);
        Assert.AreEqual("overnight-oats", result.Recommendations[0].RecipeId);
    }

    /// <summary>
    /// Priporočila izločijo alergene in upoštevajo prehranske želje.
    /// </summary>
    [TestMethod]
    public void Test_Recommend_ExcludesAllergensAndRespectsPreferences()
    {
        var service = new RecipeDiscoveryService(NewFeatureTestHelpers.CreateStore());

        var dairyFree = service.Recommend(
            NutritionGoalType.LoseWeight, Restrictions(allergies: new[] { "mleko" }), null, 5);
        Assert.AreEqual(1, dairyFree.Recommendations.Length);
        Assert.AreEqual("chicken-rice", dairyFree.Recommendations[0].RecipeId);

        var glutenFree = service.Recommend(
            NutritionGoalType.LoseWeight, Restrictions(intolerances: new[] { "gluten" }), null, 5);
        Assert.AreEqual("chicken-rice", glutenFree.Recommendations.Single().RecipeId);

        var vegetarian = service.Recommend(
            NutritionGoalType.GainMuscle, Restrictions(preferences: new[] { "vegetarijansko", "keto" }), null, 5);
        Assert.AreEqual("overnight-oats", vegetarian.Recommendations.Single().RecipeId);
        CollectionAssert.AreEqual(new[] { "keto" }, vegetarian.IgnoredPreferences);
    }

    // ---- US18 ----

    /// <summary>
    /// Iskanje po sestavinah doma vrne sestavine, ki jih imaš, in tiste, ki manjkajo.
    /// </summary>
    [TestMethod]
    public void Test_FindByIngredients_ReturnsMatchedAndMissing()
    {
        var service = new RecipeDiscoveryService(NewFeatureTestHelpers.CreateStore());

        var result = service.FindByIngredients(new[] { "banana", "ovseni", "čokolada" }, null, null);

        var match = result.Recipes.Single();
        Assert.AreEqual("overnight-oats", match.RecipeId);
        Assert.AreEqual(2, match.MatchedCount);
        Assert.AreEqual(3, match.TotalCount);
        Assert.IsFalse(match.CanCookNow);
        Assert.AreEqual("Mleko", match.Missing.Single().Name);
        CollectionAssert.AreEqual(new[] { "čokolada" }, result.UnrecognizedIngredients);
    }

    /// <summary>
    /// Recept z vsemi sestavinami je označen 'lahko kuhaš'; maxMissing omeji rezultate.
    /// </summary>
    [TestMethod]
    public void Test_FindByIngredients_CanCookNowAndMaxMissing()
    {
        var service = new RecipeDiscoveryService(NewFeatureTestHelpers.CreateStore());

        var all = service.FindByIngredients(new[] { "piščančje", "riž", "brokoli" }, 0, null);
        Assert.IsTrue(all.Recipes.Single().CanCookNow);

        var tooFew = service.FindByIngredients(new[] { "banana" }, 0, null);
        Assert.AreEqual(0, tooFew.Recipes.Length);
    }

    /// <summary>
    /// Iskanje po sestavinah upošteva omejitve uporabnika.
    /// </summary>
    [TestMethod]
    public void Test_FindByIngredients_RespectsRestrictions()
    {
        var service = new RecipeDiscoveryService(NewFeatureTestHelpers.CreateStore());

        var result = service.FindByIngredients(
            new[] { "banana", "riž" }, null, Restrictions(allergies: new[] { "laktoza" }));

        Assert.AreEqual("chicken-rice", result.Recipes.Single().RecipeId);
    }

    /// <summary>
    /// Validacija seznama sestavin doma (prazen, predolg, prekratke sestavine).
    /// </summary>
    [TestMethod]
    public void Test_ValidatePantry()
    {
        Assert.IsNotNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(null, null)));
        Assert.IsNotNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(Array.Empty<string>(), null)));
        Assert.IsNotNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(new[] { "a" }, null)));
        Assert.IsNotNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(new[] { "banana" }, -1)));
        Assert.IsNotNull(RecipeDiscoveryService.ValidatePantry(
            new PantryRequest(Enumerable.Repeat("banana", 51).ToArray(), null)));
        Assert.IsNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(new[] { "banana" }, 1)));
    }
}
