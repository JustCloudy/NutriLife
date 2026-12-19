using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za podrobno zgodovino telesnih aktivnosti (US37).
/// </summary>
[TestClass]
public class ActivityHistoryTests
{
    private static readonly DateOnly Day = new(2026, 11, 22);

    private static ActivityLogService CreateService()
    {
        return new ActivityLogService(new ActivityCalorieService());
    }

    // Day: hoja 245 + tek 343, Day+2: kolesarjenje 800
    private static (ActivityLogService Service, Guid UserId) CreateWithData()
    {
        var service = CreateService();
        var userId = Guid.NewGuid();

        service.Add(userId, Day, ActivityType.Walking, ActivityIntensity.Moderate, 60, 70);
        service.Add(userId, Day, ActivityType.Running, ActivityIntensity.Moderate, 30, 70);
        service.Add(userId, Day.AddDays(2), ActivityType.Cycling, ActivityIntensity.High, 60, 80);

        return (service, userId);
    }

    /// <summary>
    /// Zgodovina aktivnosti sešteje minute in kalorije za celotno obdobje.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_CalculatesPeriodTotals()
    {
        var (service, userId) = CreateWithData();

        var result = service.GetDetailedHistory(userId, Day, Day.AddDays(2), null, true);

        Assert.AreEqual(2, result.ActiveDays);
        Assert.AreEqual(3, result.TotalActivities);
        Assert.AreEqual(150, result.TotalMinutes);
        Assert.AreEqual(1388, result.TotalCaloriesBurned, 0.01);
        Assert.AreEqual(694.0, result.AverageCaloriesPerActiveDay, 0.01);
    }

    /// <summary>
    /// Zgodovina je privzeto razvrščena od najnovejšega dneva naprej.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_NewestFirst()
    {
        var (service, userId) = CreateWithData();

        var result = service.GetDetailedHistory(userId, Day, Day.AddDays(2), null, true);

        Assert.AreEqual(Day.AddDays(2), result.Days[0].Date);
        Assert.AreEqual(Day, result.Days[^1].Date);
    }

    /// <summary>
    /// Z newestFirst = false je zgodovina razvrščena od najstarejšega dneva.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_OldestFirst()
    {
        var (service, userId) = CreateWithData();

        var result = service.GetDetailedHistory(userId, Day, Day.AddDays(2), null, false);

        Assert.AreEqual(Day, result.Days[0].Date);
        Assert.AreEqual(Day.AddDays(2), result.Days[^1].Date);
    }

    /// <summary>
    /// Vsak dan v zgodovini vsebuje svoje posamezne aktivnosti.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_IncludesEntriesPerDay()
    {
        var (service, userId) = CreateWithData();

        var result = service.GetDetailedHistory(userId, Day, Day.AddDays(2), null, false);
        var firstDay = result.Days.Single(d => d.Date == Day);

        Assert.AreEqual(2, firstDay.Count);
        Assert.AreEqual(2, firstDay.Entries.Length);
        Assert.AreEqual(90, firstDay.TotalMinutes);
        Assert.AreEqual(588, firstDay.TotalCaloriesBurned, 0.01);
    }

    /// <summary>
    /// Dnevi izven izbranega obdobja niso vključeni.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_ExcludesDaysOutsideRange()
    {
        var (service, userId) = CreateWithData();
        service.Add(userId, Day.AddDays(10), ActivityType.Walking, ActivityIntensity.Low, 20, 70);

        var result = service.GetDetailedHistory(userId, Day, Day.AddDays(2), null, true);

        Assert.AreEqual(3, result.TotalActivities);
        Assert.AreEqual(2, result.Days.Length);
    }

    /// <summary>
    /// Filter po vrsti aktivnosti vrne samo izbrano vrsto.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_FilterByType()
    {
        var (service, userId) = CreateWithData();

        var result = service.GetDetailedHistory(
            userId, Day, Day.AddDays(2), ActivityType.Running, true);

        Assert.AreEqual(ActivityType.Running, result.ActivityTypeFilter);
        Assert.AreEqual(1, result.TotalActivities);
        Assert.AreEqual(30, result.TotalMinutes);
        Assert.AreEqual(343, result.TotalCaloriesBurned, 0.01);
        Assert.AreEqual(1, result.Days.Length);
        Assert.AreEqual(ActivityType.Running, result.Days[0].Entries[0].ActivityType);
    }

    /// <summary>
    /// Filter brez zadetkov vrne prazno zgodovino.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_FilterWithNoMatches_ReturnsEmpty()
    {
        var (service, userId) = CreateWithData();
        service.Add(userId, Day, ActivityType.Walking, ActivityIntensity.Low, 10, 70);

        var result = service.GetDetailedHistory(
            userId, Day.AddDays(1), Day.AddDays(1), ActivityType.Cycling, true);

        Assert.AreEqual(0, result.TotalActivities);
        Assert.AreEqual(0, result.Days.Length);
        Assert.AreEqual(0, result.AverageCaloriesPerActiveDay, 0.01);
    }

    /// <summary>
    /// Dan z aktivnostjo vsebuje tudi zabeležene korake.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_IncludesStepsOnActivityDay()
    {
        var (service, userId) = CreateWithData();
        service.SetSteps(userId, Day, 8000);

        var result = service.GetDetailedHistory(userId, Day, Day.AddDays(2), null, false);

        Assert.AreEqual(8000, result.Days.Single(d => d.Date == Day).Steps);
    }

    /// <summary>
    /// Brez filtra se prikažejo tudi dnevi, ko so bili zabeleženi samo koraki.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_NoFilter_IncludesStepsOnlyDays()
    {
        var (service, userId) = CreateWithData();
        service.SetSteps(userId, Day.AddDays(1), 5000);

        var result = service.GetDetailedHistory(userId, Day, Day.AddDays(2), null, false);
        var stepsOnly = result.Days.Single(d => d.Date == Day.AddDays(1));

        Assert.AreEqual(3, result.Days.Length);
        Assert.AreEqual(0, stepsOnly.Count);
        Assert.AreEqual(5000, stepsOnly.Steps);
        Assert.AreEqual(2, result.ActiveDays);
    }

    /// <summary>
    /// S filtrom po vrsti se dnevi s samimi koraki ne prikažejo.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_Filter_ExcludesStepsOnlyDays()
    {
        var (service, userId) = CreateWithData();
        service.SetSteps(userId, Day, 8000);
        service.SetSteps(userId, Day.AddDays(1), 5000);

        var result = service.GetDetailedHistory(
            userId, Day, Day.AddDays(2), ActivityType.Walking, true);

        Assert.AreEqual(1, result.Days.Length);
        Assert.AreEqual(Day, result.Days[0].Date);
        Assert.AreEqual(8000, result.Days[0].Steps);
    }

    /// <summary>
    /// 0 korakov ne ustvari dneva v zgodovini.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_ZeroSteps_DoesNotCreateDay()
    {
        var (service, userId) = CreateWithData();
        service.SetSteps(userId, Day.AddDays(1), 0);

        var result = service.GetDetailedHistory(userId, Day, Day.AddDays(2), null, false);

        Assert.AreEqual(2, result.Days.Length);
    }

    /// <summary>
    /// Brez podatkov je zgodovina prazna.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_NoData_ReturnsEmpty()
    {
        var service = CreateService();

        var result = service.GetDetailedHistory(
            Guid.NewGuid(), Day, Day.AddDays(7), null, true);

        Assert.AreEqual(0, result.Days.Length);
        Assert.AreEqual(0, result.ActiveDays);
        Assert.AreEqual(0, result.TotalActivities);
        Assert.AreEqual(0, result.TotalCaloriesBurned, 0.01);
        Assert.AreEqual(0, result.AverageCaloriesPerActiveDay, 0.01);
    }

    /// <summary>
    /// Zgodovina vsebuje samo aktivnosti prijavljenega uporabnika.
    /// </summary>
    [TestMethod]
    public void Test_DetailedHistory_SeparatesUsers()
    {
        var (service, userId) = CreateWithData();
        var other = Guid.NewGuid();
        service.Add(other, Day, ActivityType.Walking, ActivityIntensity.Low, 15, 60);

        var result = service.GetDetailedHistory(userId, Day, Day.AddDays(2), null, true);

        Assert.AreEqual(3, result.TotalActivities);
    }

    /// <summary>
    /// Brez datumov se uporabi zadnjih 30 dni.
    /// </summary>
    [TestMethod]
    public void Test_ResolvePeriod_NoParameters_UsesLast30Days()
    {
        var today = new DateOnly(2026, 11, 28);

        var (from, to) = ActivityLogService.ResolvePeriod(null, null, today);

        Assert.AreEqual(today, to);
        Assert.AreEqual(today.AddDays(-29), from);
    }

    /// <summary>
    /// Samo začetni datum: obdobje se konča danes.
    /// </summary>
    [TestMethod]
    public void Test_ResolvePeriod_OnlyFrom_EndsToday()
    {
        var today = new DateOnly(2026, 11, 28);
        var start = new DateOnly(2026, 11, 1);

        var (from, to) = ActivityLogService.ResolvePeriod(start, null, today);

        Assert.AreEqual(start, from);
        Assert.AreEqual(today, to);
    }

    /// <summary>
    /// Samo končni datum: obdobje se začne 30 dni prej.
    /// </summary>
    [TestMethod]
    public void Test_ResolvePeriod_OnlyTo_StartsThirtyDaysBefore()
    {
        var today = new DateOnly(2026, 11, 28);
        var end = new DateOnly(2026, 11, 15);

        var (from, to) = ActivityLogService.ResolvePeriod(null, end, today);

        Assert.AreEqual(end, to);
        Assert.AreEqual(end.AddDays(-29), from);
    }

    /// <summary>
    /// Podana oba datuma ostaneta nespremenjena.
    /// </summary>
    [TestMethod]
    public void Test_ResolvePeriod_BothGiven_AreUnchanged()
    {
        var today = new DateOnly(2026, 11, 28);
        var start = new DateOnly(2026, 10, 1);
        var end = new DateOnly(2026, 10, 31);

        var (from, to) = ActivityLogService.ResolvePeriod(start, end, today);

        Assert.AreEqual(start, from);
        Assert.AreEqual(end, to);
    }
}
