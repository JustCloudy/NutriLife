using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class ActivityLogServiceTests
{
    private static readonly DateOnly Day = new(2026, 11, 22);

    private static ActivityLogService CreateService()
    {
        return new ActivityLogService(new ActivityCalorieService());
    }

    // ---- Aktivnosti ----

    [TestMethod]
    public void Test_Add_SavesCorrectData()
    {
        var service = CreateService();
        var userId = Guid.NewGuid();

        var result = service.Add(
            userId, Day, ActivityType.Walking, ActivityIntensity.Moderate, 60, 70);

        Assert.AreNotEqual(Guid.Empty, result.Id);
        Assert.AreEqual(userId, result.UserId);
        Assert.AreEqual(Day, result.Date);
        Assert.AreEqual(ActivityType.Walking, result.ActivityType);
        Assert.AreEqual(ActivityIntensity.Moderate, result.Intensity);
        Assert.AreEqual(60, result.DurationMinutes);
        Assert.AreEqual(70, result.WeightKg, 0.01);
    }

    [TestMethod]
    public void Test_Add_CalculatesCalories()
    {
        var service = CreateService();

        // 3.5 * 70 * 1 h = 245
        var result = service.Add(
            Guid.NewGuid(), Day, ActivityType.Walking, ActivityIntensity.Moderate, 60, 70);

        Assert.AreEqual(3.5, result.Met, 0.001);
        Assert.AreEqual(245, result.CaloriesBurned, 0.01);
    }

    [TestMethod]
    public void Test_GetEntries_ReturnsOnlyRequestedDay()
    {
        var service = CreateService();
        var userId = Guid.NewGuid();

        service.Add(userId, Day, ActivityType.Walking, ActivityIntensity.Moderate, 60, 70);
        service.Add(userId, Day, ActivityType.Running, ActivityIntensity.Moderate, 30, 70);
        service.Add(userId, Day.AddDays(-1), ActivityType.Cycling, ActivityIntensity.High, 45, 70);

        var entries = service.GetEntries(userId, Day);

        Assert.AreEqual(2, entries.Length);
    }

    [TestMethod]
    public void Test_GetEntries_NoEntries_ReturnsEmpty()
    {
        var service = CreateService();

        var entries = service.GetEntries(Guid.NewGuid(), Day);

        Assert.AreEqual(0, entries.Length);
    }

    [TestMethod]
    public void Test_GetEntries_SeparatesUsers()
    {
        var service = CreateService();
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();

        service.Add(user1, Day, ActivityType.Walking, ActivityIntensity.Low, 30, 60);
        service.Add(user2, Day, ActivityType.Running, ActivityIntensity.High, 30, 80);

        var entries = service.GetEntries(user1, Day);

        Assert.AreEqual(1, entries.Length);
        Assert.AreEqual(ActivityType.Walking, entries[0].ActivityType);
    }

    [TestMethod]
    public void Test_GetDaySummary_SumsMinutesAndCalories()
    {
        var service = CreateService();
        var userId = Guid.NewGuid();

        service.Add(userId, Day, ActivityType.Walking, ActivityIntensity.Moderate, 60, 70);  // 245
        service.Add(userId, Day, ActivityType.Running, ActivityIntensity.Moderate, 30, 70);  // 343

        var summary = service.GetDaySummary(userId, Day);

        Assert.AreEqual(2, summary.Count);
        Assert.AreEqual(90, summary.TotalMinutes);
        Assert.AreEqual(588, summary.TotalCaloriesBurned, 0.01);
    }

    [TestMethod]
    public void Test_GetDaySummary_NoEntries_AllZero()
    {
        var service = CreateService();

        var summary = service.GetDaySummary(Guid.NewGuid(), Day);

        Assert.AreEqual(0, summary.Count);
        Assert.AreEqual(0, summary.TotalMinutes);
        Assert.AreEqual(0, summary.TotalCaloriesBurned, 0.01);
    }

    [TestMethod]
    public void Test_GetHistory_GroupsByDay_Sorted()
    {
        var service = CreateService();
        var userId = Guid.NewGuid();

        service.Add(userId, Day.AddDays(2), ActivityType.Cycling, ActivityIntensity.High, 60, 80);  // 800
        service.Add(userId, Day, ActivityType.Walking, ActivityIntensity.Moderate, 60, 70);         // 245
        service.Add(userId, Day, ActivityType.Running, ActivityIntensity.Moderate, 30, 70);         // 343
        service.Add(userId, Day.AddDays(10), ActivityType.Walking, ActivityIntensity.Low, 20, 70);

        var history = service.GetHistory(userId, Day, Day.AddDays(2));

        Assert.AreEqual(2, history.Length);
        Assert.AreEqual(Day, history[0].Date);
        Assert.AreEqual(2, history[0].Count);
        Assert.AreEqual(588, history[0].TotalCaloriesBurned, 0.01);
        Assert.AreEqual(Day.AddDays(2), history[1].Date);
        Assert.AreEqual(800, history[1].TotalCaloriesBurned, 0.01);
    }

    [TestMethod]
    public void Test_GetHistory_NoEntries_ReturnsEmpty()
    {
        var service = CreateService();

        var history = service.GetHistory(Guid.NewGuid(), Day, Day.AddDays(7));

        Assert.AreEqual(0, history.Length);
    }

    [TestMethod]
    public void Test_Delete_RemovesEntry()
    {
        var service = CreateService();
        var userId = Guid.NewGuid();
        var entry = service.Add(
            userId, Day, ActivityType.Walking, ActivityIntensity.Moderate, 60, 70);

        Assert.IsTrue(service.Delete(userId, entry.Id));
        Assert.AreEqual(0, service.GetEntries(userId, Day).Length);
        Assert.IsFalse(service.Delete(userId, entry.Id));
    }

    [TestMethod]
    public void Test_Delete_OtherUser_ReturnsFalse()
    {
        var service = CreateService();
        var entry = service.Add(
            Guid.NewGuid(), Day, ActivityType.Walking, ActivityIntensity.Moderate, 60, 70);

        Assert.IsFalse(service.Delete(Guid.NewGuid(), entry.Id));
    }

    // ---- Koraki ----

    [TestMethod]
    public void Test_SetSteps_SavesSteps()
    {
        var service = CreateService();
        var userId = Guid.NewGuid();

        service.SetSteps(userId, Day, 6500);

        Assert.AreEqual(6500, service.GetSteps(userId, Day));
    }

    [TestMethod]
    public void Test_SetSteps_ReplacesValueForSameDay()
    {
        var service = CreateService();
        var userId = Guid.NewGuid();

        service.SetSteps(userId, Day, 3000);
        service.SetSteps(userId, Day, 6000);

        Assert.AreEqual(6000, service.GetSteps(userId, Day));
    }

    [TestMethod]
    public void Test_GetSteps_NoEntry_ReturnsZero()
    {
        var service = CreateService();

        Assert.AreEqual(0, service.GetSteps(Guid.NewGuid(), Day));
    }

    [TestMethod]
    public void Test_GetSteps_SeparatesUsers()
    {
        var service = CreateService();
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();

        service.SetSteps(user1, Day, 4000);
        service.SetSteps(user2, Day, 9000);

        Assert.AreEqual(4000, service.GetSteps(user1, Day));
        Assert.AreEqual(9000, service.GetSteps(user2, Day));
    }

    [TestMethod]
    public void Test_GetStepHistory_ReturnsOnlyDaysInRange_Sorted()
    {
        var service = CreateService();
        var userId = Guid.NewGuid();

        service.SetSteps(userId, Day.AddDays(2), 3000);
        service.SetSteps(userId, Day, 1000);
        service.SetSteps(userId, Day.AddDays(1), 2000);
        service.SetSteps(userId, Day.AddDays(10), 9999);

        var history = service.GetStepHistory(userId, Day, Day.AddDays(2));

        Assert.AreEqual(3, history.Length);
        Assert.AreEqual(Day, history[0].Date);
        Assert.AreEqual(1000, history[0].Steps);
        Assert.AreEqual(Day.AddDays(2), history[2].Date);
        Assert.AreEqual(3000, history[2].Steps);
    }

    [TestMethod]
    public void Test_GetStepHistory_NoEntries_ReturnsEmpty()
    {
        var service = CreateService();

        var history = service.GetStepHistory(Guid.NewGuid(), Day, Day.AddDays(7));

        Assert.AreEqual(0, history.Length);
    }

    [TestMethod]
    public void Test_Steps_AreIndependentFromActivities()
    {
        var service = CreateService();
        var userId = Guid.NewGuid();

        service.SetSteps(userId, Day, 8000);
        service.Add(userId, Day, ActivityType.Walking, ActivityIntensity.Moderate, 60, 70);

        Assert.AreEqual(8000, service.GetSteps(userId, Day));
        Assert.AreEqual(1, service.GetEntries(userId, Day).Length);
    }
}