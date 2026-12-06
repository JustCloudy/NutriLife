using Microsoft.VisualStudio.TestTools.UnitTesting;

// US25 - Razmerje zaužitih in porabljenih kalorij
[TestClass]
public class EnergyBalanceServiceTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);

    private static (EnergyBalanceService Service, FoodLogService Food, ActivityLogService Activity, DailyTargetService Targets) Create()
    {
        var food = new FoodLogService();
        var activity = new ActivityLogService(new ActivityCalorieService());
        var targets = new DailyTargetService();
        return (new EnergyBalanceService(food, activity, targets), food, activity, targets);
    }

    [TestMethod]
    public void Test_GetDay_CombinesFoodAndActivity()
    {
        var (service, food, activity, _) = Create();
        var userId = Guid.NewGuid();

        food.AddEntry(userId, null, "Kosilo", 100, Day, MealType.Lunch, 2000, 10, 10, 10);
        var burned = activity.Add(userId, Day, ActivityType.Walking, ActivityIntensity.Moderate, 60, 70).CaloriesBurned;

        var result = service.GetDay(userId, Day);

        Assert.AreEqual(2000, result.ConsumedCalories, 0.01);
        Assert.AreEqual(Math.Round(burned, 1), result.BurnedCalories, 0.01);
        Assert.AreEqual(Math.Round(2000 - burned, 1), result.NetCalories, 0.1);
        Assert.IsNotNull(result.ConsumedToBurnedRatio);
        Assert.IsNull(result.RemainingCalories);
        Assert.AreEqual("Presežek kalorij", result.Status);
    }

    [TestMethod]
    public void Test_GetDay_WithTarget_AddsBurnedCaloriesToBudget()
    {
        var (service, food, activity, targets) = Create();
        var userId = Guid.NewGuid();
        NewFeatureTestHelpers.SetCalorieTarget(targets, userId, 2000);

        food.AddEntry(userId, null, "Kosilo", 100, Day, MealType.Lunch, 2000, 10, 10, 10);
        var burned = activity.Add(userId, Day, ActivityType.Running, ActivityIntensity.High, 30, 70).CaloriesBurned;

        var result = service.GetDay(userId, Day);

        Assert.AreEqual(2000, result.TargetCalories!.Value);
        Assert.AreEqual(Math.Round(burned, 1), result.RemainingCalories!.Value, 0.1);
        Assert.AreEqual("Pod dnevnim ciljem", result.Status);
    }

    [TestMethod]
    public void Test_GetDay_NoData()
    {
        var (service, _, _, _) = Create();

        var result = service.GetDay(Guid.NewGuid(), Day);

        Assert.AreEqual(0.0, result.ConsumedCalories);
        Assert.IsNull(result.ConsumedToBurnedRatio);
        Assert.AreEqual("Ni podatkov", result.Status);
    }

    [TestMethod]
    public void Test_GetPeriod_SumsDays()
    {
        var (service, food, _, _) = Create();
        var userId = Guid.NewGuid();

        food.AddEntry(userId, null, "A", 100, Day, MealType.Lunch, 1000, 1, 1, 1);
        food.AddEntry(userId, null, "B", 100, Day.AddDays(1), MealType.Lunch, 500, 1, 1, 1);

        var result = service.GetPeriod(userId, Day, Day.AddDays(4));

        Assert.AreEqual(5, result.Days.Length);
        Assert.AreEqual(1500, result.TotalConsumed, 0.01);
        Assert.AreEqual(0, result.TotalBurned, 0.01);
        Assert.AreEqual(300, result.AverageNetPerDay, 0.01);
    }

    [TestMethod]
    public void Test_DescribeStatus_AllBranches()
    {
        Assert.AreEqual("Ni podatkov", EnergyBalanceService.DescribeStatus(0, 0, 0, null));
        Assert.AreEqual("Primanjkljaj kalorij", EnergyBalanceService.DescribeStatus(100, 200, -100, null));
        Assert.AreEqual("Ravnovesje", EnergyBalanceService.DescribeStatus(100, 100, 0, null));
        Assert.AreEqual("Nad dnevnim ciljem", EnergyBalanceService.DescribeStatus(100, 0, 100, -5));
    }
}
