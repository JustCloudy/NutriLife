using System;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za validacijo kataloga živil in prehranskega dnevnika ter robne primere FoodLogService (US07–US10).
/// </summary>
[TestClass]
public sealed class FoodValidationTests
{
    /// <summary>
    /// Živilo brez imena ali s prekratkim imenom je zavrnjeno.
    /// </summary>
    [TestMethod]
    public void Test_FoodValidate_RejectsMissingOrShortName()
    {
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest(
            " ", "Sadje", 50, 1, 10, 1)));
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest(
            "A", "Sadje", 50, 1, 10, 1)));
    }

    /// <summary>
    /// Predolgo ime ali kategorija je zavrnjena.
    /// </summary>
    [TestMethod]
    public void Test_FoodValidate_RejectsLongNameAndCategory()
    {
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest(
            new string('a', 121), "Sadje", 50, 1, 10, 1)));
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest(
            "Jabolko", new string('a', 61), 50, 1, 10, 1)));
    }

    /// <summary>
    /// Manjkajoče ali nerealne hranilne vrednosti so zavrnjene.
    /// </summary>
    [TestMethod]
    public void Test_FoodValidate_RejectsInvalidNutritionValues()
    {
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest("Food", null, null, 1, 1, 1)));
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest("Food", null, -1, 1, 1, 1)));
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest("Food", null, 1001, 1, 1, 1)));
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest("Food", null, 10, null, 1, 1)));
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest("Food", null, 10, 101, 1, 1)));
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest("Food", null, 10, 1, null, 1)));
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest("Food", null, 10, 1, -1, 1)));
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest("Food", null, 10, 1, 1, null)));
        Assert.IsNotNull(FoodEndpoints.Validate(new CreateFoodRequest("Food", null, 10, 1, 1, 101)));
    }

    /// <summary>
    /// Mejne hranilne vrednosti so sprejete.
    /// </summary>
    [TestMethod]
    public void Test_FoodValidate_AcceptsBoundaryValues()
    {
        Assert.IsNull(FoodEndpoints.Validate(new CreateFoodRequest(
            "  Jabolko  ", null, 0, 0, 100, 0)));
        Assert.IsNull(FoodEndpoints.Validate(new CreateFoodRequest(
            "Ovseni kosmici", new string('a', 60), 1000, 100, 0, 100)));
    }

    /// <summary>
    /// Vnos zavrne neveljavno količino in neveljaven obrok.
    /// </summary>
    [TestMethod]
    public void Test_FoodLogValidate_RejectsInvalidQuantityAndMealType()
    {
        var foods = new FoodService();

        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, null, null, null, 10, 1, 1, 1), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, 0, null, null, 10, 1, 1, 1), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, 10001, null, null, 10, 1, 1, 1), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, 100, null, (MealType)99, 10, 1, 1, 1), foods));
    }

    /// <summary>
    /// Če je podan foodId, mora živilo obstajati v katalogu.
    /// </summary>
    [TestMethod]
    public void Test_FoodLogValidate_RequiresExistingCatalogFoodWhenFoodIdProvided()
    {
        var foods = new FoodService();
        var unknownId = Guid.NewGuid();

        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(unknownId, null, null, 100, null, null, null, null, null, null), foods));

        var knownFood = foods.Search(null, null)[0];
        Assert.IsNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(knownFood.Id, null, null, 100, null, null, null, null, null, null), foods));
    }

    /// <summary>
    /// Pri ročnem vnosu so ime in vsa hranila obvezni.
    /// </summary>
    [TestMethod]
    public void Test_FoodLogValidate_ValidatesManualFoodFields()
    {
        var foods = new FoodService();

        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, " ", null, 100, null, null, 10, 1, 1, 1), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "A", null, 100, null, null, 10, 1, 1, 1), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, 100, null, null, null, 1, 1, 1), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, 100, null, null, 1001, 1, 1, 1), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, 100, null, null, 10, null, 1, 1), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, 100, null, null, 10, 101, 1, 1), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, 100, null, null, 10, 1, null, 1), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, 100, null, null, 10, 1, 101, 1), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, 100, null, null, 10, 1, 1, null), foods));
        Assert.IsNotNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "Food", null, 100, null, null, 10, 1, 1, 101), foods));
    }

    /// <summary>
    /// Veljaven ročni vnos je sprejet.
    /// </summary>
    [TestMethod]
    public void Test_FoodLogValidate_AcceptsValidManualFood()
    {
        var foods = new FoodService();

        Assert.IsNull(FoodLogEndpoints.Validate(
            new FoodLogEntryRequest(null, "  Homemade meal  ", null, 10000, null, MealType.Dinner, 1000, 100, 100, 100), foods));
    }

    /// <summary>
    /// Brez datuma se vrnejo vsi vnosi, razvrščeni po datumu.
    /// </summary>
    [TestMethod]
    public void Test_FoodLogService_GetEntriesWithoutDate_ReturnsAllEntriesInDateOrder()
    {
        var service = new FoodLogService();
        var userId = Guid.NewGuid();
        var later = new DateOnly(2026, 12, 2);
        var earlier = new DateOnly(2026, 12, 1);

        service.AddEntry(userId, null, "Later", 100, later, MealType.Lunch, 100, 10, 10, 10);
        service.AddEntry(userId, null, "Earlier", 100, earlier, MealType.Breakfast, 100, 10, 10, 10);

        var entries = service.GetEntries(userId);

        Assert.AreEqual(2, entries.Length);
        Assert.AreEqual(earlier, entries[0].Date);
        Assert.AreEqual(later, entries[1].Date);
    }

    /// <summary>
    /// Prazen dan ima ničelne seštevke in vse skupine obrokov.
    /// </summary>
    [TestMethod]
    public void Test_FoodLogService_GetDiaryForEmptyDay_ReturnsZeroTotalsAndEveryMealGroup()
    {
        var service = new FoodLogService();
        var userId = Guid.NewGuid();
        var date = new DateOnly(2026, 12, 1);

        var diary = service.GetDiaryByDate(userId, date);

        Assert.AreEqual(0, diary.TotalCalories);
        Assert.AreEqual(0, diary.TotalProteinG);
        Assert.AreEqual(Enum.GetValues<MealType>().Length, diary.Meals.Length);
        Assert.IsTrue(Array.TrueForAll(diary.Meals, meal => meal.Entries.Length == 0));
    }

    /// <summary>
    /// Brisanje za neznanega uporabnika vrne false.
    /// </summary>
    [TestMethod]
    public void Test_FoodLogService_DeleteEntry_UnknownUserReturnsFalse()
    {
        var service = new FoodLogService();

        Assert.IsFalse(service.DeleteEntry(Guid.NewGuid(), Guid.NewGuid()));
    }
}
