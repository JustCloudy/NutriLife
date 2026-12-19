using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za StepService: cilj korakov in napredek (US24).
/// </summary>
[TestClass]
public class StepServiceTests
{
    private static readonly DateOnly Day = new(2026, 11, 22);

    private static (StepService Steps, ActivityLogService Log) Create()
    {
        var log = new ActivityLogService(new ActivityCalorieService());
        return (new StepService(log), log);
    }

    /// <summary>
    /// Brez nastavljenega cilja korakov branje vrne null.
    /// </summary>
    [TestMethod]
    public void Test_GetGoal_NotSet_ReturnsNull()
    {
        var (service, _) = Create();

        Assert.IsNull(service.GetGoal(Guid.NewGuid()));
    }

    /// <summary>
    /// Cilj korakov se shrani.
    /// </summary>
    [TestMethod]
    public void Test_SetGoal_SavesGoal()
    {
        var (service, _) = Create();
        var userId = Guid.NewGuid();

        service.SetGoal(userId, 8000);

        Assert.AreEqual(8000, service.GetGoal(userId));
    }

    /// <summary>
    /// Nov cilj korakov zamenja prejšnjega.
    /// </summary>
    [TestMethod]
    public void Test_SetGoal_ReplacesPreviousGoal()
    {
        var (service, _) = Create();
        var userId = Guid.NewGuid();

        service.SetGoal(userId, 8000);
        service.SetGoal(userId, 12000);

        Assert.AreEqual(12000, service.GetGoal(userId));
    }

    /// <summary>
    /// Cilji so ločeni po uporabnikih.
    /// </summary>
    [TestMethod]
    public void Test_GetGoal_SeparatesUsers()
    {
        var (service, _) = Create();
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();

        service.SetGoal(user1, 5000);
        service.SetGoal(user2, 12000);

        Assert.AreEqual(5000, service.GetGoal(user1));
        Assert.AreEqual(12000, service.GetGoal(user2));
    }

    /// <summary>
    /// Brez cilja se uporabi privzeti cilj 10.000 korakov.
    /// </summary>
    [TestMethod]
    public void Test_GetProgress_DefaultGoal_WhenNotSet()
    {
        var (service, log) = Create();
        var userId = Guid.NewGuid();

        log.SetSteps(userId, Day, 5000);
        var progress = service.GetProgress(userId, Day);

        Assert.AreEqual(StepService.DefaultGoal, progress.GoalSteps);
        Assert.IsTrue(progress.IsDefaultGoal);
        Assert.AreEqual(50.0, progress.PercentComplete, 0.01);
    }

    /// <summary>
    /// Pod ciljem: odstotek in preostanek korakov sta pravilna.
    /// </summary>
    [TestMethod]
    public void Test_GetProgress_BelowGoal()
    {
        var (service, log) = Create();
        var userId = Guid.NewGuid();

        service.SetGoal(userId, 10000);
        log.SetSteps(userId, Day, 7500);
        var progress = service.GetProgress(userId, Day);

        Assert.AreEqual(7500, progress.Steps);
        Assert.AreEqual(75.0, progress.PercentComplete, 0.01);
        Assert.AreEqual(2500, progress.RemainingSteps);
        Assert.IsFalse(progress.GoalReached);
        Assert.IsFalse(progress.IsDefaultGoal);
    }

    /// <summary>
    /// Točno doseženo število korakov pomeni dosežen cilj.
    /// </summary>
    [TestMethod]
    public void Test_GetProgress_ExactlyGoal_IsReached()
    {
        var (service, log) = Create();
        var userId = Guid.NewGuid();

        service.SetGoal(userId, 8000);
        log.SetSteps(userId, Day, 8000);
        var progress = service.GetProgress(userId, Day);

        Assert.IsTrue(progress.GoalReached);
        Assert.AreEqual(0, progress.RemainingSteps);
        Assert.AreEqual(100.0, progress.PercentComplete, 0.01);
    }

    /// <summary>
    /// Nad ciljem je preostanek 0.
    /// </summary>
    [TestMethod]
    public void Test_GetProgress_AboveGoal_RemainingIsZero()
    {
        var (service, log) = Create();
        var userId = Guid.NewGuid();

        service.SetGoal(userId, 10000);
        log.SetSteps(userId, Day, 12000);
        var progress = service.GetProgress(userId, Day);

        Assert.IsTrue(progress.GoalReached);
        Assert.AreEqual(0, progress.RemainingSteps);
        Assert.AreEqual(120.0, progress.PercentComplete, 0.01);
    }

    /// <summary>
    /// Brez vnosa je napredek 0 korakov.
    /// </summary>
    [TestMethod]
    public void Test_GetProgress_NoEntry_ZeroSteps()
    {
        var (service, _) = Create();
        var userId = Guid.NewGuid();

        service.SetGoal(userId, 10000);
        var progress = service.GetProgress(userId, Day);

        Assert.AreEqual(0, progress.Steps);
        Assert.AreEqual(0.0, progress.PercentComplete, 0.01);
        Assert.AreEqual(10000, progress.RemainingSteps);
        Assert.IsFalse(progress.GoalReached);
    }

    /// <summary>
    /// Napredek uporablja zadnji vnos korakov za dan.
    /// </summary>
    [TestMethod]
    public void Test_GetProgress_UsesLatestLoggedSteps()
    {
        var (service, log) = Create();
        var userId = Guid.NewGuid();

        service.SetGoal(userId, 10000);
        log.SetSteps(userId, Day, 3000);
        log.SetSteps(userId, Day, 6000);

        Assert.AreEqual(6000, service.GetProgress(userId, Day).Steps);
    }

    /// <summary>
    /// Zgodovina vrne samo dneve v obdobju, razvrščene po datumu.
    /// </summary>
    [TestMethod]
    public void Test_GetHistory_ReturnsOnlyDaysInRange_Sorted()
    {
        var (service, log) = Create();
        var userId = Guid.NewGuid();

        log.SetSteps(userId, Day.AddDays(2), 3000);
        log.SetSteps(userId, Day, 1000);
        log.SetSteps(userId, Day.AddDays(1), 2000);
        log.SetSteps(userId, Day.AddDays(10), 9999);

        var history = service.GetHistory(userId, Day, Day.AddDays(2));

        Assert.AreEqual(3, history.Length);
        Assert.AreEqual(Day, history[0].Date);
        Assert.AreEqual(Day.AddDays(2), history[2].Date);
        Assert.AreEqual(3000, history[2].Steps);
    }

    /// <summary>
    /// Brez vnosov je zgodovina prazna.
    /// </summary>
    [TestMethod]
    public void Test_GetHistory_NoEntries_ReturnsEmpty()
    {
        var (service, _) = Create();

        var history = service.GetHistory(Guid.NewGuid(), Day, Day.AddDays(7));

        Assert.AreEqual(0, history.Length);
    }

    /// <summary>
    /// Zgodovina uporablja cilj, ki ga je nastavil uporabnik.
    /// </summary>
    [TestMethod]
    public void Test_GetHistory_UsesUserGoal()
    {
        var (service, log) = Create();
        var userId = Guid.NewGuid();

        service.SetGoal(userId, 5000);
        log.SetSteps(userId, Day, 5000);

        var history = service.GetHistory(userId, Day, Day);

        Assert.AreEqual(1, history.Length);
        Assert.AreEqual(5000, history[0].GoalSteps);
        Assert.IsTrue(history[0].GoalReached);
    }
}
