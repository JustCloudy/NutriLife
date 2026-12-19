using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za MealPlanService: načrt obrokov (US19) in hranila načrta (US36).
/// </summary>
[TestClass]
public class MealPlanServiceTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static (MealPlanService Service, DailyTargetService Targets) Create()
    {
        var targets = new DailyTargetService();
        return (new MealPlanService(NewFeatureTestHelpers.CreateStore(), targets), targets);
    }

    /// <summary>
    /// Načrt obrokov razporedi recepte po dnevih in seštej kalorije dneva.
    /// </summary>
    [TestMethod]
    public void Test_Add_And_GetPlan_GroupsByDay()
    {
        var (service, _) = Create();
        var userId = Guid.NewGuid();

        service.Add(userId, Monday, MealType.Lunch, "chicken-rice", 2);
        service.Add(userId, Monday, MealType.Breakfast, "overnight-oats", 1);

        var plan = service.GetPlan(userId, Monday, Monday.AddDays(6));

        Assert.AreEqual(7, plan.Length);
        Assert.AreEqual(2, plan[0].Meals.Length);
        Assert.AreEqual(MealType.Breakfast, plan[0].Meals[0].MealType);
        Assert.AreEqual(1128.2m, plan[0].Total.Calories);
        Assert.IsNull(plan[0].CalorieDifference);
        Assert.AreEqual(0, plan[1].Meals.Length);
    }

    /// <summary>
    /// Neobstoječ recept ni dodan v načrt.
    /// </summary>
    [TestMethod]
    public void Test_Add_UnknownRecipe_ReturnsNull()
    {
        var (service, _) = Create();
        Assert.IsNull(service.Add(Guid.NewGuid(), Monday, MealType.Lunch, "missing", 1));
    }

    /// <summary>
    /// Hranila celotnega načrta: skupaj in povprečje na načrtovan dan (US36).
    /// </summary>
    [TestMethod]
    public void Test_GetNutrition_TotalsAndAverage()
    {
        var (service, targets) = Create();
        var userId = Guid.NewGuid();
        NewFeatureTestHelpers.SetCalorieTarget(targets, userId, 2000);

        service.Add(userId, Monday, MealType.Breakfast, "overnight-oats", 1);
        service.Add(userId, Monday, MealType.Lunch, "chicken-rice", 2);
        service.Add(userId, Monday.AddDays(2), MealType.Breakfast, "overnight-oats", 1);

        var result = service.GetNutrition(userId, Monday, Monday.AddDays(6));

        Assert.AreEqual(2, result.PlannedDays);
        Assert.AreEqual(3, result.PlannedMeals);
        Assert.AreEqual(1485.4m, result.Total.Calories);
        Assert.AreEqual(742.7m, result.AveragePerPlannedDay.Calories);
        Assert.AreEqual(-871.8m, result.Days[0].CalorieDifference!.Value);
    }

    /// <summary>
    /// Prazen načrt ima povprečje 0.
    /// </summary>
    [TestMethod]
    public void Test_GetNutrition_EmptyPlan()
    {
        var (service, _) = Create();

        var result = service.GetNutrition(Guid.NewGuid(), Monday, Monday.AddDays(6));

        Assert.AreEqual(0, result.PlannedDays);
        Assert.AreEqual(0m, result.AveragePerPlannedDay.Calories);
    }

    /// <summary>
    /// Vnos v načrtu se lahko spremeni in izbriše; tuji ali neobstoječ vnos ne.
    /// </summary>
    [TestMethod]
    public void Test_Update_And_Delete()
    {
        var (service, _) = Create();
        var userId = Guid.NewGuid();
        var entry = service.Add(userId, Monday, MealType.Lunch, "chicken-rice", 2)!;

        var updated = service.Update(userId, entry.Id, Monday.AddDays(1), MealType.Dinner, "overnight-oats", 3);
        Assert.IsNotNull(updated);
        Assert.AreEqual("overnight-oats", updated!.RecipeId);
        Assert.AreEqual(3, updated!.Servings);

        Assert.IsNull(service.Update(userId, entry.Id, Monday, MealType.Dinner, "missing", 1));
        Assert.IsNull(service.Update(userId, Guid.NewGuid(), Monday, MealType.Dinner, "overnight-oats", 1));
        Assert.IsNull(service.Update(Guid.NewGuid(), entry.Id, Monday, MealType.Dinner, "overnight-oats", 1));

        Assert.IsTrue(service.Delete(userId, entry.Id));
        Assert.IsFalse(service.Delete(userId, entry.Id));
        Assert.AreEqual(0, service.GetEntries(userId, Monday, Monday.AddDays(6)).Length);
    }

    /// <summary>
    /// Validacija zahteve: datum, obrok, recept in število porcij.
    /// </summary>
    [TestMethod]
    public void Test_Validate()
    {
        var (service, _) = Create();

        Assert.IsNotNull(service.Validate(new MealPlanEntryRequest(null, MealType.Lunch, "chicken-rice", 1)));
        Assert.IsNotNull(service.Validate(new MealPlanEntryRequest(Monday, null, "chicken-rice", 1)));
        Assert.IsNotNull(service.Validate(new MealPlanEntryRequest(Monday, (MealType)99, "chicken-rice", 1)));
        Assert.IsNotNull(service.Validate(new MealPlanEntryRequest(Monday, MealType.Lunch, " ", 1)));
        Assert.IsNotNull(service.Validate(new MealPlanEntryRequest(Monday, MealType.Lunch, "chicken-rice", 0)));
        Assert.IsNotNull(service.Validate(new MealPlanEntryRequest(Monday, MealType.Lunch, "missing", 1)));
        Assert.IsNull(service.Validate(new MealPlanEntryRequest(Monday, MealType.Lunch, "chicken-rice", null)));
    }

    /// <summary>
    /// Privzeto obdobje je trenutni teden od ponedeljka do nedelje.
    /// </summary>
    [TestMethod]
    public void Test_ResolvePeriod_DefaultsToCurrentWeek()
    {
        var wednesday = new DateOnly(2026, 12, 9);
        var sunday = new DateOnly(2026, 12, 13);

        Assert.AreEqual((Monday, Monday.AddDays(6)), MealPlanService.ResolvePeriod(null, null, wednesday));
        Assert.AreEqual((Monday, Monday.AddDays(6)), MealPlanService.ResolvePeriod(null, null, sunday));
        Assert.AreEqual((Monday, Monday.AddDays(6)), MealPlanService.ResolvePeriod(Monday, null, sunday));
        Assert.AreEqual((Monday, Monday.AddDays(6)), MealPlanService.ResolvePeriod(null, Monday.AddDays(6), sunday));

        Assert.IsNotNull(MealPlanService.ValidatePeriod(sunday, Monday));
        Assert.IsNotNull(MealPlanService.ValidatePeriod(Monday, Monday.AddDays(40)));
        Assert.IsNull(MealPlanService.ValidatePeriod(Monday, sunday));
    }
}
