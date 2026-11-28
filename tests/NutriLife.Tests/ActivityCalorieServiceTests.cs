using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class ActivityCalorieServiceTests
{
    [TestMethod]
    public void Test_Estimate_Walking_Moderate()
    {
        var service = new ActivityCalorieService();

        // 3.5 * 70 * 1 h = 245
        var result = service.Estimate(ActivityType.Walking, ActivityIntensity.Moderate, 60, 70);

        Assert.AreEqual(3.5, result.Met, 0.001);
        Assert.AreEqual(245, result.CaloriesBurned, 0.01);
    }

    [TestMethod]
    public void Test_Estimate_Running_HalfHour()
    {
        var service = new ActivityCalorieService();

        // 9.8 * 70 * 0.5 h = 343
        var result = service.Estimate(ActivityType.Running, ActivityIntensity.Moderate, 30, 70);

        Assert.AreEqual(343, result.CaloriesBurned, 0.01);
    }

    [TestMethod]
    public void Test_Estimate_Cycling_High()
    {
        var service = new ActivityCalorieService();

        // 10 * 80 * 1 h = 800
        var result = service.Estimate(ActivityType.Cycling, ActivityIntensity.High, 60, 80);

        Assert.AreEqual(800, result.CaloriesBurned, 0.01);
    }

    [TestMethod]
    public void Test_Estimate_DoubleDuration_DoublesCalories()
    {
        var service = new ActivityCalorieService();

        var half = service.Estimate(ActivityType.Running, ActivityIntensity.Moderate, 30, 60);
        var full = service.Estimate(ActivityType.Running, ActivityIntensity.Moderate, 60, 60);

        Assert.AreEqual(294, half.CaloriesBurned, 0.01);
        Assert.AreEqual(588, full.CaloriesBurned, 0.01);
    }

    [TestMethod]
    public void Test_Estimate_HeavierPerson_BurnsMore()
    {
        var service = new ActivityCalorieService();

        var light = service.Estimate(ActivityType.Walking, ActivityIntensity.Moderate, 60, 60);
        var heavy = service.Estimate(ActivityType.Walking, ActivityIntensity.Moderate, 60, 90);

        Assert.IsTrue(heavy.CaloriesBurned > light.CaloriesBurned);
    }

    [TestMethod]
    public void Test_GetMet_IncreasesWithIntensity()
    {
        var service = new ActivityCalorieService();

        foreach (var type in Enum.GetValues<ActivityType>())
        {
            var low = service.GetMet(type, ActivityIntensity.Low);
            var moderate = service.GetMet(type, ActivityIntensity.Moderate);
            var high = service.GetMet(type, ActivityIntensity.High);

            Assert.IsTrue(low < moderate, $"{type}: Low mora biti manjsi od Moderate");
            Assert.IsTrue(moderate < high, $"{type}: Moderate mora biti manjsi od High");
        }
    }

    [TestMethod]
    public void Test_GetAll_ReturnsAllCombinations()
    {
        var service = new ActivityCalorieService();

        var all = service.GetAll();

        Assert.AreEqual(9, all.Length);
    }
}