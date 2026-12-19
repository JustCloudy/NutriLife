using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za DailyTargetService: izračun dnevnih ciljev kalorij in makrohranil (US05).
/// </summary>
[TestClass]
public class DailyTargetServiceTests
{
    /// <summary>
    /// Izračun za moškega z vzdrževanjem teže po formuli Mifflin-St Jeor.
    /// </summary>
    [TestMethod]
    public void Test_Calculate_Maintain_Male()
    {
        var service = new DailyTargetService();

        // BMR = 10*80 + 6.25*180 - 5*30 + 5 = 1780, TDEE = 1780 * 1.55 = 2759
        var result = service.Calculate(
            30, TargetSex.Male, 180, 80,
            TargetActivityLevel.Moderate, NutritionGoalType.MaintainWeight);

        Assert.AreEqual(1780, result.Bmr, 0.01);
        Assert.AreEqual(2759, result.Tdee, 0.01);
        Assert.AreEqual(2759, result.Calories);
        Assert.AreEqual(128, result.ProteinG);   // 1.6 g/kg
        Assert.AreEqual(77, result.FatG);        // 25 % kalorij
        Assert.AreEqual(389, result.CarbsG);     // preostanek
    }

    /// <summary>
    /// Pri hujšanju se od TDEE odšteje kalorični primanjkljaj.
    /// </summary>
    [TestMethod]
    public void Test_Calculate_LoseWeight_SubtractsCalories()
    {
        var service = new DailyTargetService();

        var result = service.Calculate(
            30, TargetSex.Male, 180, 80,
            TargetActivityLevel.Moderate, NutritionGoalType.LoseWeight);

        Assert.AreEqual(2259, result.Calories);  // 2759 - 500
        Assert.AreEqual(160, result.ProteinG);   // 2.0 g/kg
    }

    /// <summary>
    /// Pri pridobivanju mišic se TDEE poveča.
    /// </summary>
    [TestMethod]
    public void Test_Calculate_GainMuscle_AddsCalories()
    {
        var service = new DailyTargetService();

        var result = service.Calculate(
            30, TargetSex.Male, 180, 80,
            TargetActivityLevel.Moderate, NutritionGoalType.GainMuscle);

        Assert.AreEqual(3059, result.Calories);  // 2759 + 300
        Assert.AreEqual(144, result.ProteinG);   // 1.8 g/kg
    }

    /// <summary>
    /// Ženska ima pri enakih podatkih nižji BMR kot moški.
    /// </summary>
    [TestMethod]
    public void Test_Calculate_Female_LowerBmrThanMale()
    {
        var service = new DailyTargetService();

        var male = service.Calculate(
            30, TargetSex.Male, 170, 70,
            TargetActivityLevel.Light, NutritionGoalType.MaintainWeight);
        var female = service.Calculate(
            30, TargetSex.Female, 170, 70,
            TargetActivityLevel.Light, NutritionGoalType.MaintainWeight);

        Assert.AreEqual(166, male.Bmr - female.Bmr, 0.01); // razlika +5 in -161
    }

    /// <summary>
    /// Višja stopnja aktivnosti pomeni več kalorij.
    /// </summary>
    [TestMethod]
    public void Test_Calculate_HigherActivity_MoreCalories()
    {
        var service = new DailyTargetService();

        var low = service.Calculate(
            30, TargetSex.Male, 180, 80,
            TargetActivityLevel.Sedentary, NutritionGoalType.MaintainWeight);
        var high = service.Calculate(
            30, TargetSex.Male, 180, 80,
            TargetActivityLevel.VeryActive, NutritionGoalType.MaintainWeight);

        Assert.IsTrue(high.Calories > low.Calories);
    }

    /// <summary>
    /// Kalorije nikoli ne padejo pod varnostni minimum.
    /// </summary>
    [TestMethod]
    public void Test_Calculate_NeverBelowMinimumCalories()
    {
        var service = new DailyTargetService();

        var result = service.Calculate(
            80, TargetSex.Female, 150, 40,
            TargetActivityLevel.Sedentary, NutritionGoalType.LoseWeight);

        Assert.AreEqual(1200, result.Calories);
    }

    /// <summary>
    /// Makrohranila nikoli niso negativna.
    /// </summary>
    [TestMethod]
    public void Test_Calculate_MacrosAreNotNegative()
    {
        var service = new DailyTargetService();

        var result = service.Calculate(
            80, TargetSex.Female, 150, 40,
            TargetActivityLevel.Sedentary, NutritionGoalType.LoseWeight);

        Assert.IsTrue(result.ProteinG >= 0);
        Assert.IsTrue(result.CarbsG >= 0);
        Assert.IsTrue(result.FatG >= 0);
    }

    /// <summary>
    /// Shranjeni cilji se lahko preberejo.
    /// </summary>
    [TestMethod]
    public void Test_Save_And_GetTarget()
    {
        var service = new DailyTargetService();
        var userId = Guid.NewGuid();
        var calculation = new DailyTargetCalculation(1780, 2759, 2759, 128, 389, 77);

        var saved = service.Save(userId, calculation, "Calculated");
        var loaded = service.GetTarget(userId);

        Assert.IsNotNull(loaded);
        Assert.AreEqual(userId, loaded.UserId);
        Assert.AreEqual(2759, loaded.Calories);
        Assert.AreEqual("Calculated", loaded.Source);
        Assert.AreEqual(saved, loaded);
    }

    /// <summary>
    /// Novi cilji zamenjajo prejšnje.
    /// </summary>
    [TestMethod]
    public void Test_Save_ReplacesPreviousTarget()
    {
        var service = new DailyTargetService();
        var userId = Guid.NewGuid();

        service.Save(userId, new DailyTargetCalculation(0, 0, 2000, 100, 250, 60), "Manual");
        service.Save(userId, new DailyTargetCalculation(0, 0, 2500, 150, 300, 80), "Manual");

        Assert.AreEqual(2500, service.GetTarget(userId)!.Calories);
    }

    /// <summary>
    /// Brez shranjenih ciljev branje vrne null.
    /// </summary>
    [TestMethod]
    public void Test_GetTarget_NoTarget_ReturnsNull()
    {
        var service = new DailyTargetService();

        Assert.IsNull(service.GetTarget(Guid.NewGuid()));
    }

    /// <summary>
    /// Cilji so ločeni po uporabnikih.
    /// </summary>
    [TestMethod]
    public void Test_GetTarget_SeparatesUsers()
    {
        var service = new DailyTargetService();
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();

        service.Save(user1, new DailyTargetCalculation(0, 0, 2000, 100, 250, 60), "Manual");
        service.Save(user2, new DailyTargetCalculation(0, 0, 3000, 200, 350, 90), "Manual");

        Assert.AreEqual(2000, service.GetTarget(user1)!.Calories);
        Assert.AreEqual(3000, service.GetTarget(user2)!.Calories);
    }
}
