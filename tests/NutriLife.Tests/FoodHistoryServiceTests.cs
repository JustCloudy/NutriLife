using Microsoft.VisualStudio.TestTools.UnitTesting;

// US12 - Pregled preteklih dni in zaužite hrane
[TestClass]
public class FoodHistoryServiceTests
{
    private static readonly DateOnly Day1 = new(2026, 12, 1);
    private static readonly DateOnly Day2 = new(2026, 12, 2);
    private static readonly DateOnly Day3 = new(2026, 12, 3);

    [TestMethod]
    public void Test_GetHistory_ReturnsEveryDayInPeriodWithTotals()
    {
        var log = new FoodLogService();
        var targets = new DailyTargetService();
        var service = new FoodHistoryService(log, targets);
        var userId = Guid.NewGuid();

        log.AddEntry(userId, null, "Kosilo", 100, Day1, MealType.Lunch, 1900, 10, 10, 10);
        log.AddEntry(userId, null, "Zajtrk", 100, Day3, MealType.Breakfast, 1000, 5, 5, 5);
        log.AddEntry(userId, null, "Izven obdobja", 100, new DateOnly(2026, 12, 10), MealType.Snack, 500, 1, 1, 1);

        var result = service.GetHistory(userId, Day1, Day3, includeEntries: false);

        Assert.AreEqual(3, result.Days.Length);
        Assert.AreEqual(Day3, result.Days[0].Date);
        Assert.AreEqual(2, result.DaysWithEntries);
        Assert.AreEqual(2900, result.TotalCalories, 0.01);
        Assert.AreEqual(1450, result.AverageCaloriesPerLoggedDay, 0.01);
        Assert.IsNull(result.DaysWithinTarget);
        Assert.IsNull(result.Days[0].Entries);
    }

    [TestMethod]
    public void Test_GetHistory_ComparesWithDailyTarget()
    {
        var log = new FoodLogService();
        var targets = new DailyTargetService();
        var service = new FoodHistoryService(log, targets);
        var userId = Guid.NewGuid();
        NewFeatureTestHelpers.SetCalorieTarget(targets, userId, 2000);

        log.AddEntry(userId, null, "Kosilo", 100, Day1, MealType.Lunch, 1900, 10, 10, 10);
        log.AddEntry(userId, null, "Zajtrk", 100, Day2, MealType.Breakfast, 1000, 5, 5, 5);

        var result = service.GetHistory(userId, Day1, Day3, includeEntries: true, newestFirst: false);

        Assert.AreEqual(Day1, result.Days[0].Date);
        Assert.AreEqual(-100, result.Days[0].CalorieDifference!.Value, 0.01);
        Assert.IsTrue(result.Days[0].WithinTarget == true);
        Assert.IsTrue(result.Days[1].WithinTarget == false);
        Assert.IsNull(result.Days[2].WithinTarget);
        Assert.AreEqual(1, result.DaysWithinTarget!.Value);
        Assert.AreEqual(1, result.Days[0].Entries!.Length);
    }

    [TestMethod]
    public void Test_GetHistory_EmptyPeriod_ReturnsZeroAverage()
    {
        var service = new FoodHistoryService(new FoodLogService(), new DailyTargetService());

        var result = service.GetHistory(Guid.NewGuid(), Day1, Day1, includeEntries: false);

        Assert.AreEqual(0, result.DaysWithEntries);
        Assert.AreEqual(0.0, result.AverageCaloriesPerLoggedDay);
    }

    [TestMethod]
    public void Test_ResolvePeriod_DefaultsToLastSevenDays()
    {
        var (from, to) = FoodHistoryService.ResolvePeriod(null, null, Day3);
        Assert.AreEqual(Day3.AddDays(-6), from);
        Assert.AreEqual(Day3, to);

        var (from2, to2) = FoodHistoryService.ResolvePeriod(Day1, null, Day3);
        Assert.AreEqual(Day1, from2);
        Assert.AreEqual(Day1.AddDays(6), to2);
    }

    [TestMethod]
    public void Test_ValidatePeriod_RejectsInvalidRanges()
    {
        Assert.IsNull(FoodHistoryService.ValidatePeriod(Day1, Day3));
        Assert.IsNotNull(FoodHistoryService.ValidatePeriod(Day3, Day1));
        Assert.IsNotNull(FoodHistoryService.ValidatePeriod(Day1, Day1.AddDays(400)));
    }
}
