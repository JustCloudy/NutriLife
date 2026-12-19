using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za FoodLogService: prehranski dnevnik (US08–US10).
/// </summary>
[TestClass]
public class FoodLogServiceTests
{
    /// <summary>
    /// Hranila vnosa se preračunajo glede na količino v gramih (US08).
    /// </summary>
    [TestMethod]
    public void Test_AddEntry_ShouldCalculateNutrientsByQuantityInGrams()
    {
        var service = new FoodLogService();
        var userId = Guid.NewGuid();
        var date = new DateOnly(2026, 11, 29);

        var entry = service.AddEntry(
            userId,
            null,
            "Piščančja prsa",
            250,
            date,
            MealType.Lunch,
            120,
            22.5,
            0,
            2.6);

        Assert.AreEqual(300.0, entry.Calories);
        Assert.AreEqual(56.2, entry.ProteinG);
        Assert.AreEqual(0.0, entry.CarbsG);
        Assert.AreEqual(6.5, entry.FatG);
        Assert.AreEqual(MealType.Lunch, entry.MealType);
    }

    /// <summary>
    /// Filter po datumu vrne samo vnose tega dne.
    /// </summary>
    [TestMethod]
    public void Test_GetEntries_FilteredByDate_ShouldReturnOnlyMatchingDay()
    {
        var service = new FoodLogService();
        var userId = Guid.NewGuid();
        var day1 = new DateOnly(2026, 11, 28);
        var day2 = new DateOnly(2026, 11, 29);

        service.AddEntry(userId, null, "Banana", 100, day1, MealType.Snack, 89, 1.1, 22.8, 0.3);
        service.AddEntry(userId, null, "Ovsena kaša", 80, day2, MealType.Breakfast, 372, 13.5, 60.0, 7.0);

        var entriesDay2 = service.GetEntries(userId, day2);

        Assert.AreEqual(1, entriesDay2.Length);
        Assert.AreEqual("Ovsena kaša", entriesDay2[0].FoodName);
    }

    /// <summary>
    /// Dnevnik združi vnose po obrokih in izračuna dnevne seštevke (US09).
    /// </summary>
    [TestMethod]
    public void Test_GetDiaryByDate_ShouldGroupEntriesByMealAndSumDailyTotals()
    {
        var service = new FoodLogService();
        var userId = Guid.NewGuid();
        var date = new DateOnly(2026, 11, 29);

        service.AddEntry(userId, null, "Ovsena kaša", 100, date, MealType.Breakfast, 372, 13.5, 60.0, 7.0);
        service.AddEntry(userId, null, "Piščančja prsa", 200, date, MealType.Lunch, 120, 22.5, 0, 2.6);

        var diary = service.GetDiaryByDate(userId, date);

        Assert.AreEqual(612.0, diary.TotalCalories);
        Assert.AreEqual(58.5, diary.TotalProteinG);

        var lunch = diary.Meals.Single(m => m.MealType == MealType.Lunch);
        Assert.AreEqual(240.0, lunch.Calories);
        Assert.AreEqual(45.0, lunch.ProteinG);
        Assert.AreEqual(1, lunch.Entries.Length);
    }

    /// <summary>
    /// Dnevni povzetek sešteje vsa hranila in število vnosov (US10).
    /// </summary>
    [TestMethod]
    public void Test_GetDailySummary_ShouldSumAllNutrientsAndEntriesForDay()
    {
        var service = new FoodLogService();
        var userId = Guid.NewGuid();
        var date = new DateOnly(2026, 11, 29);

        service.AddEntry(userId, null, "Jabolko", 100, date, MealType.Snack, 52, 0.3, 13.8, 0.2);
        service.AddEntry(userId, null, "Beli riž", 100, date, MealType.Dinner, 130, 2.7, 28.2, 0.3);

        var summary = service.GetDailySummary(userId, date);

        Assert.AreEqual(2, summary.EntryCount);
        Assert.AreEqual(182.0, summary.TotalCalories);
        Assert.AreEqual(3.0, summary.TotalProteinG);
        Assert.AreEqual(42.0, summary.TotalCarbsG);
        Assert.AreEqual(0.5, summary.TotalFatG);
    }

    /// <summary>
    /// Brisanje odstrani obstoječ vnos.
    /// </summary>
    [TestMethod]
    public void Test_DeleteEntry_ShouldRemoveExistingEntry()
    {
        var service = new FoodLogService();
        var userId = Guid.NewGuid();
        var date = new DateOnly(2026, 11, 29);

        var entry = service.AddEntry(userId, null, "Jabolko", 150, date, MealType.Snack, 52, 0.3, 13.8, 0.2);

        Assert.IsTrue(service.DeleteEntry(userId, entry.Id));
        Assert.AreEqual(0, service.GetEntries(userId, date).Length);
        Assert.IsFalse(service.DeleteEntry(userId, entry.Id));
    }
}
