using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Robni primeri za ActivityLevelService (US33), ki jih prek HTTP ni mogoče doseči.
/// </summary>
[TestClass]
public class ActivityLevelEdgeCaseTests
{
    /// <summary>
    /// Neznana stopnja aktivnosti (vrednost izven enuma) mora vrniti prazen opis
    /// in privzeti faktor 1,2, da izračun dnevnih ciljev ne pade.
    /// </summary>
    [TestMethod]
    public void Test_Describe_UnknownActivityLevel_ReturnsEmptyDescriptionAndDefaultFactor()
    {
        var option = ActivityLevelService.Describe((TargetActivityLevel)99);

        Assert.AreEqual(string.Empty, option.Description);
        Assert.AreEqual(1.2, option.Factor, 0.001);
    }
}
