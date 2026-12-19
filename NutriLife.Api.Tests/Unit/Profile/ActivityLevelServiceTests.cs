using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za ActivityLevelService: izbira stopnje telesne aktivnosti (US33).
/// </summary>
[TestClass]
public class ActivityLevelServiceTests
{
    /// <summary>
    /// Shranjevanje zapiše pravilne podatke za uporabnika.
    /// </summary>
    [TestMethod]
    public void Test_Set_SavesCorrectData()
    {
        var service = new ActivityLevelService();
        var userId = Guid.NewGuid();

        var result = service.Set(userId, TargetActivityLevel.Moderate);

        Assert.AreEqual(userId, result.UserId);
        Assert.AreEqual(TargetActivityLevel.Moderate, result.Level);
    }

    /// <summary>
    /// Branje vrne shranjeno stopnjo aktivnosti.
    /// </summary>
    [TestMethod]
    public void Test_Get_ReturnsSavedLevel()
    {
        var service = new ActivityLevelService();
        var userId = Guid.NewGuid();
        service.Set(userId, TargetActivityLevel.Light);

        var setting = service.Get(userId);

        Assert.IsNotNull(setting);
        Assert.AreEqual(TargetActivityLevel.Light, setting.Level);
    }

    /// <summary>
    /// Brez izbire branje vrne null.
    /// </summary>
    [TestMethod]
    public void Test_Get_NoSelection_ReturnsNull()
    {
        var service = new ActivityLevelService();

        Assert.IsNull(service.Get(Guid.NewGuid()));
    }

    /// <summary>
    /// Nova izbira zamenja prejšnjo.
    /// </summary>
    [TestMethod]
    public void Test_Set_ReplacesPreviousSelection()
    {
        var service = new ActivityLevelService();
        var userId = Guid.NewGuid();

        service.Set(userId, TargetActivityLevel.Sedentary);
        service.Set(userId, TargetActivityLevel.VeryActive);

        Assert.AreEqual(TargetActivityLevel.VeryActive, service.Get(userId)!.Level);
    }

    /// <summary>
    /// Podatki enega uporabnika niso vidni drugemu.
    /// </summary>
    [TestMethod]
    public void Test_Get_SeparatesUsers()
    {
        var service = new ActivityLevelService();
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();

        service.Set(user1, TargetActivityLevel.Light);
        service.Set(user2, TargetActivityLevel.VeryActive);

        Assert.AreEqual(TargetActivityLevel.Light, service.Get(user1)!.Level);
        Assert.AreEqual(TargetActivityLevel.VeryActive, service.Get(user2)!.Level);
    }

    /// <summary>
    /// Brisanje odstrani izbrano stopnjo aktivnosti.
    /// </summary>
    [TestMethod]
    public void Test_Delete_RemovesSelection()
    {
        var service = new ActivityLevelService();
        var userId = Guid.NewGuid();
        service.Set(userId, TargetActivityLevel.Moderate);

        Assert.IsTrue(service.Delete(userId));
        Assert.IsNull(service.Get(userId));
    }

    /// <summary>
    /// Brisanje brez izbire vrne false.
    /// </summary>
    [TestMethod]
    public void Test_Delete_NoSelection_ReturnsFalse()
    {
        var service = new ActivityLevelService();

        Assert.IsFalse(service.Delete(Guid.NewGuid()));
    }

    /// <summary>
    /// Seznam možnosti vsebuje vse 4 stopnje aktivnosti.
    /// </summary>
    [TestMethod]
    public void Test_GetOptions_ReturnsAllFourLevels()
    {
        var service = new ActivityLevelService();

        var options = service.GetOptions();

        Assert.AreEqual(4, options.Length);
    }

    /// <summary>
    /// Faktor aktivnosti narašča z višjo stopnjo.
    /// </summary>
    [TestMethod]
    public void Test_GetOptions_FactorIncreasesWithLevel()
    {
        var service = new ActivityLevelService();

        var options = service.GetOptions();

        for (var i = 1; i < options.Length; i++)
        {
            Assert.IsTrue(
                options[i].Factor > options[i - 1].Factor,
                $"{options[i].Level} mora imeti višji faktor kot {options[i - 1].Level}");
        }
    }

    /// <summary>
    /// Vsaka možnost ima opis za prikaz uporabniku.
    /// </summary>
    [TestMethod]
    public void Test_GetOptions_AllHaveDescription()
    {
        var service = new ActivityLevelService();

        foreach (var option in service.GetOptions())
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(option.Description));
        }
    }

    /// <summary>
    /// Opis stopnje uporablja isti faktor kot izračun dnevnih ciljev.
    /// </summary>
    [TestMethod]
    public void Test_Describe_UsesSameFactorAsDailyTargets()
    {
        foreach (var level in Enum.GetValues<TargetActivityLevel>())
        {
            Assert.AreEqual(
                DailyTargetService.GetActivityFactor(level),
                ActivityLevelService.Describe(level).Factor,
                0.0001);
        }
    }

    /// <summary>
    /// Znane stopnje imajo pravilne faktorje (1,2 / 1,375 / 1,55 / 1,725).
    /// </summary>
    [TestMethod]
    public void Test_Describe_KnownFactors()
    {
        Assert.AreEqual(1.2, ActivityLevelService.Describe(TargetActivityLevel.Sedentary).Factor, 0.0001);
        Assert.AreEqual(1.375, ActivityLevelService.Describe(TargetActivityLevel.Light).Factor, 0.0001);
        Assert.AreEqual(1.55, ActivityLevelService.Describe(TargetActivityLevel.Moderate).Factor, 0.0001);
        Assert.AreEqual(1.725, ActivityLevelService.Describe(TargetActivityLevel.VeryActive).Factor, 0.0001);
    }
}
