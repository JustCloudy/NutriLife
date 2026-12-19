using System;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za validacijo sestavin doma (US18) in obdobja načrta obrokov (US19).
/// </summary>
[TestClass]
public sealed class RecipeValidationTests
{
    /// <summary>
    /// Seznam sestavin ne sme biti prazen.
    /// </summary>
    [TestMethod]
    public void Test_ValidatePantry_RejectsNullOrEmptyIngredients()
    {
        Assert.IsNotNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(null, null)));
        Assert.IsNotNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(Array.Empty<string>(), null)));
    }

    /// <summary>
    /// Več kot 50 sestavin je zavrnjenih.
    /// </summary>
    [TestMethod]
    public void Test_ValidatePantry_RejectsTooManyIngredients()
    {
        var ingredients = Enumerable.Repeat("food", RecipeDiscoveryService.MaxPantryItems + 1).ToArray();

        Assert.IsNotNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(ingredients, null)));
    }

    /// <summary>
    /// Prazna sestavina ali sestavina z 1 znakom je zavrnjena.
    /// </summary>
    [TestMethod]
    public void Test_ValidatePantry_RejectsBlankOrShortIngredient()
    {
        Assert.IsNotNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(new[] { "rice", " " }, null)));
        Assert.IsNotNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(new[] { "a" }, null)));
    }

    /// <summary>
    /// Negativen maxMissing je zavrnjen.
    /// </summary>
    [TestMethod]
    public void Test_ValidatePantry_RejectsNegativeMaxMissing()
    {
        Assert.IsNotNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(new[] { "rice" }, -1)));
    }

    /// <summary>
    /// Mejna veljavna zahteva je sprejeta.
    /// </summary>
    [TestMethod]
    public void Test_ValidatePantry_AcceptsBoundaryRequest()
    {
        var ingredients = Enumerable.Repeat("food", RecipeDiscoveryService.MaxPantryItems).ToArray();

        Assert.IsNull(RecipeDiscoveryService.ValidatePantry(new PantryRequest(ingredients, 0)));
    }

    /// <summary>
    /// Obrnjen razpon datumov je zavrnjen.
    /// </summary>
    [TestMethod]
    public void Test_MealPlanValidatePeriod_RejectsReversedDates()
    {
        Assert.IsNotNull(MealPlanService.ValidatePeriod(
            new DateOnly(2026, 12, 2),
            new DateOnly(2026, 12, 1)));
    }

    /// <summary>
    /// Obdobje, daljše od 31 dni, je zavrnjeno.
    /// </summary>
    [TestMethod]
    public void Test_MealPlanValidatePeriod_RejectsPeriodsLongerThanMaximum()
    {
        Assert.IsNotNull(MealPlanService.ValidatePeriod(
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 2, 1)));
    }

    /// <summary>
    /// Obdobje točno 31 dni je sprejeto.
    /// </summary>
    [TestMethod]
    public void Test_MealPlanValidatePeriod_AcceptsMaximumPeriod()
    {
        Assert.IsNull(MealPlanService.ValidatePeriod(
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 1, 31)));
    }
}
