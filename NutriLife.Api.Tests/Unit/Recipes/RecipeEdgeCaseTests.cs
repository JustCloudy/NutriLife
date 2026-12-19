using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Robni primeri za priporočanje receptov (US16) in načrt obrokov (US19).
/// </summary>
[TestClass]
public class RecipeEdgeCaseTests
{
    /// <summary>
    /// Prazna alergija (samo presledki) se ne sme upoštevati,
    /// zato morata biti priporočena oba vzorčna recepta.
    /// </summary>
    [TestMethod]
    public void Test_Recommend_IgnoresBlankAllergy()
    {
        var service = new RecipeDiscoveryService(NewFeatureTestHelpers.CreateStore());
        var restrictions = new UserDietaryRestrictions(
            Guid.NewGuid(), new[] { " " }, Array.Empty<string>(), Array.Empty<string>(), null, DateTime.UtcNow);

        var result = service.Recommend(NutritionGoalType.LoseWeight, restrictions, null, 5);

        Assert.AreEqual(2, result.Recommendations.Length);
    }

    /// <summary>
    /// Vnos v načrtu obrokov mora hraniti ID uporabnika in ime recepta iz kataloga.
    /// </summary>
    [TestMethod]
    public void Test_Add_StoresUserIdAndRecipeName()
    {
        var userId = Guid.NewGuid();
        var service = new MealPlanService(NewFeatureTestHelpers.CreateStore(), new DailyTargetService());

        var entry = service.Add(userId, new DateOnly(2026, 12, 7), MealType.Breakfast, "overnight-oats", 1)!;

        Assert.AreEqual(userId, entry.UserId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(entry.RecipeName));
    }
}
