using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za NutritionGoalService: izbira prehranskega cilja (US04, US32).
/// </summary>
[TestClass]
public class NutritionGoalServiceTests
{
    /// <summary>
    /// Shranjevanje cilja zapiše vrsto cilja in ciljno težo (US04).
    /// </summary>
    [TestMethod]
    public void Test_SetGoal_SavesCorrectData()
    {
        var service = new NutritionGoalService();
        var userId = Guid.NewGuid();

        var result = service.SetGoal(userId, NutritionGoalType.LoseWeight, 70);

        Assert.AreEqual(userId, result.UserId);
        Assert.AreEqual(NutritionGoalType.LoseWeight, result.GoalType);
        Assert.AreEqual(70, result.TargetWeightKg);
    }

    /// <summary>
    /// Cilj se lahko shrani brez ciljne teže.
    /// </summary>
    [TestMethod]
    public void Test_SetGoal_WithoutTargetWeight()
    {
        var service = new NutritionGoalService();
        var userId = Guid.NewGuid();

        var result = service.SetGoal(userId, NutritionGoalType.MaintainWeight, null);

        Assert.IsNull(result.TargetWeightKg);
    }

    /// <summary>
    /// Nov cilj zamenja prejšnjega.
    /// </summary>
    [TestMethod]
    public void Test_SetGoal_ReplacesExistingGoal()
    {
        var service = new NutritionGoalService();
        var userId = Guid.NewGuid();

        service.SetGoal(userId, NutritionGoalType.LoseWeight, 70);
        service.SetGoal(userId, NutritionGoalType.GainMuscle, 85);

        var goal = service.GetGoal(userId);

        Assert.IsNotNull(goal);
        Assert.AreEqual(NutritionGoalType.GainMuscle, goal.GoalType);
        Assert.AreEqual(85, goal.TargetWeightKg);
    }

    /// <summary>
    /// Brez cilja branje vrne null.
    /// </summary>
    [TestMethod]
    public void Test_GetGoal_NoGoal_ReturnsNull()
    {
        var service = new NutritionGoalService();

        Assert.IsNull(service.GetGoal(Guid.NewGuid()));
    }

    /// <summary>
    /// Cilji so ločeni po uporabnikih.
    /// </summary>
    [TestMethod]
    public void Test_GetGoal_SeparatesUsers()
    {
        var service = new NutritionGoalService();
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();

        service.SetGoal(user1, NutritionGoalType.LoseWeight, null);
        service.SetGoal(user2, NutritionGoalType.GainMuscle, null);

        Assert.AreEqual(NutritionGoalType.LoseWeight, service.GetGoal(user1)!.GoalType);
        Assert.AreEqual(NutritionGoalType.GainMuscle, service.GetGoal(user2)!.GoalType);
    }

    /// <summary>
    /// Brisanje odstrani cilj.
    /// </summary>
    [TestMethod]
    public void Test_DeleteGoal_RemovesGoal()
    {
        var service = new NutritionGoalService();
        var userId = Guid.NewGuid();
        service.SetGoal(userId, NutritionGoalType.LoseWeight, null);

        Assert.IsTrue(service.DeleteGoal(userId));
        Assert.IsNull(service.GetGoal(userId));
    }

    /// <summary>
    /// Brisanje brez cilja vrne false.
    /// </summary>
    [TestMethod]
    public void Test_DeleteGoal_NoGoal_ReturnsFalse()
    {
        var service = new NutritionGoalService();

        Assert.IsFalse(service.DeleteGoal(Guid.NewGuid()));
    }
}
