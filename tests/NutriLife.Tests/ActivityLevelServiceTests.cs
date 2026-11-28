using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class ActivityLevelServiceTests
{
    [TestMethod]
    public void Test_Set_SavesCorrectData()
    {
        var service = new ActivityLevelService();
        var userId = Guid.NewGuid();

        var result = service.Set(userId, TargetActivityLevel.Moderate);

        Assert.AreEqual(userId, result.UserId);
        Assert.AreEqual(TargetActivityLevel.Moderate, result.Level);
    }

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

    [TestMethod]
    public void Test_Get_NoSelection_ReturnsNull()
    {
        var service = new ActivityLevelService();

        Assert.IsNull(service.Get(Guid.NewGuid()));
    }

    [TestMethod]
    public void Test_Set_ReplacesPreviousSelection()
    {
        var service = new ActivityLevelService();
        var userId = Guid.NewGuid();

        service.Set(userId, TargetActivityLevel.Sedentary);
        service.Set(userId, TargetActivityLevel.VeryActive);

        Assert.AreEqual(TargetActivityLevel.VeryActive, service.Get(userId)!.Level);
    }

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

    [TestMethod]
    public void Test_Delete_RemovesSelection()
    {
        var service = new ActivityLevelService();
        var userId = Guid.NewGuid();
        service.Set(userId, TargetActivityLevel.Moderate);

        Assert.IsTrue(service.Delete(userId));
        Assert.IsNull(service.Get(userId));
    }

    [TestMethod]
    public void Test_Delete_NoSelection_ReturnsFalse()
    {
        var service = new ActivityLevelService();

        Assert.IsFalse(service.Delete(Guid.NewGuid()));
    }

    [TestMethod]
    public void Test_GetOptions_ReturnsAllFourLevels()
    {
        var service = new ActivityLevelService();

        var options = service.GetOptions();

        Assert.AreEqual(4, options.Length);
    }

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

    [TestMethod]
    public void Test_GetOptions_AllHaveDescription()
    {
        var service = new ActivityLevelService();

        foreach (var option in service.GetOptions())
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(option.Description));
        }
    }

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

    [TestMethod]
    public void Test_Describe_KnownFactors()
    {
        Assert.AreEqual(1.2, ActivityLevelService.Describe(TargetActivityLevel.Sedentary).Factor, 0.0001);
        Assert.AreEqual(1.375, ActivityLevelService.Describe(TargetActivityLevel.Light).Factor, 0.0001);
        Assert.AreEqual(1.55, ActivityLevelService.Describe(TargetActivityLevel.Moderate).Factor, 0.0001);
        Assert.AreEqual(1.725, ActivityLevelService.Describe(TargetActivityLevel.VeryActive).Factor, 0.0001);
    }
}