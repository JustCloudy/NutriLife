using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Robni primeri za ActivityLogService (US22, US37): uporabnik brez podatkov in združevanje po dnevih.
/// </summary>
[TestClass]
public class ActivityEdgeCaseTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);

    /// <summary>
    /// Za uporabnika, ki še ni vnesel nobene aktivnosti ali korakov,
    /// morajo vse metode vrniti prazne rezultate in ne smejo vreči izjeme.
    /// </summary>
    [TestMethod]
    public void Test_EmptyUser_ServicesReturnEmptyResults()
    {
        var userId = Guid.NewGuid();
        var activity = new ActivityLogService(new ActivityCalorieService());

        Assert.AreEqual(0, activity.GetHistory(userId, Day, Day).Length);
        Assert.AreEqual(0, activity.GetStepHistory(userId, Day, Day).Length);
        Assert.AreEqual(0, activity.GetDetailedHistory(userId, Day, Day, null, true).Days.Length);
        Assert.AreEqual(0, activity.GetSteps(userId, Day));
    }

    /// <summary>
    /// Dve aktivnosti na isti dan morata biti v zgodovini združeni v en dan s številom vnosov 2.
    /// </summary>
    [TestMethod]
    public void Test_GetHistory_GroupsActivitiesOfSameDay()
    {
        var userId = Guid.NewGuid();
        var activity = new ActivityLogService(new ActivityCalorieService());
        activity.Add(userId, Day, ActivityType.Walking, ActivityIntensity.Low, 30, 70);
        activity.Add(userId, Day, ActivityType.Running, ActivityIntensity.Low, 20, 70);

        var history = activity.GetHistory(userId, Day, Day);

        Assert.AreEqual(1, history.Length);
        Assert.AreEqual(2, history[0].Count);
    }
}
