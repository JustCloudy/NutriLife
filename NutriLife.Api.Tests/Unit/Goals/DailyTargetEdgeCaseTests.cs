using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Dodatni testi za DailyTargetService (US05): vsi faktorji aktivnosti in vsi prehranski cilji.
/// </summary>
[TestClass]
public class DailyTargetEdgeCaseTests
{
    /// <summary>
    /// Vsaka stopnja aktivnosti mora vrniti svoj faktor po Harris-Benedictovi lestvici
    /// (1,2 / 1,375 / 1,55 / 1,725).
    /// </summary>
    [TestMethod]
    public void Test_GetActivityFactor_AllLevels()
    {
        Assert.AreEqual(1.2, DailyTargetService.GetActivityFactor(TargetActivityLevel.Sedentary), 0.001);
        Assert.AreEqual(1.375, DailyTargetService.GetActivityFactor(TargetActivityLevel.Light), 0.001);
        Assert.AreEqual(1.55, DailyTargetService.GetActivityFactor(TargetActivityLevel.Moderate), 0.001);
        Assert.AreEqual(1.725, DailyTargetService.GetActivityFactor(TargetActivityLevel.VeryActive), 0.001);
    }

    /// <summary>
    /// Pri enakih podatkih mora hujšanje dati manj kalorij kot vzdrževanje, pridobivanje mišic pa več.
    /// Beljakovine se računajo kot 2,0 / 1,6 / 1,8 g na kg telesne teže.
    /// </summary>
    [TestMethod]
    public void Test_Calculate_AllGoals()
    {
        var service = new DailyTargetService();

        var lose = service.Calculate(30, TargetSex.Female, 165, 60, TargetActivityLevel.Light, NutritionGoalType.LoseWeight);
        var keep = service.Calculate(30, TargetSex.Female, 165, 60, TargetActivityLevel.Light, NutritionGoalType.MaintainWeight);
        var gain = service.Calculate(30, TargetSex.Female, 165, 60, TargetActivityLevel.Light, NutritionGoalType.GainMuscle);

        Assert.IsTrue(lose.Calories < keep.Calories);
        Assert.IsTrue(gain.Calories > keep.Calories);
        Assert.AreEqual(120, lose.ProteinG);
        Assert.AreEqual(96, keep.ProteinG);
        Assert.AreEqual(108, gain.ProteinG);
    }
}
