using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za RecipeShoppingService: sestavine recepta na seznam (US21).
/// </summary>
[TestClass]
public class RecipeShoppingServiceTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static (RecipeShoppingService Service, ShoppingService Shopping, MealPlanService MealPlan) Create()
    {
        var store = NewFeatureTestHelpers.CreateStore();
        var shopping = new ShoppingService();
        var mealPlan = new MealPlanService(store, new DailyTargetService());
        return (new RecipeShoppingService(store, shopping, mealPlan), shopping, mealPlan);
    }

    /// <summary>
    /// Sestavine recepta se dodajo na seznam, preračunane na izbrano število porcij.
    /// </summary>
    [TestMethod]
    public void Test_AddRecipe_AddsScaledIngredients()
    {
        var (service, shopping, _) = Create();
        var userId = Guid.NewGuid();

        var result = service.AddRecipe(userId, "overnight-oats", 2)!;

        Assert.AreEqual(3, result.Added.Length);
        Assert.AreEqual(0, result.Updated.Length);

        var oats = shopping.GetAll(userId).Single(i => i.Name == "Ovseni kosmiči");
        Assert.AreEqual(100m, oats.Quantity);
        Assert.AreEqual("g", oats.Unit);
        Assert.AreEqual("overnight-oats", oats.RecipeId);

        var milk = shopping.GetAll(userId).Single(i => i.Name == "Mleko");
        Assert.AreEqual(300m, milk.Quantity);
        Assert.AreEqual("ml", milk.Unit);
    }

    /// <summary>
    /// Ponovno dodajanje istega recepta sešteje količine namesto podvojenih artiklov.
    /// </summary>
    [TestMethod]
    public void Test_AddRecipe_Twice_MergesQuantities()
    {
        var (service, shopping, _) = Create();
        var userId = Guid.NewGuid();

        service.AddRecipe(userId, "overnight-oats", null);
        var second = service.AddRecipe(userId, "overnight-oats", 1)!;

        Assert.AreEqual(0, second.Added.Length);
        Assert.AreEqual(3, second.Updated.Length);
        Assert.AreEqual(3, shopping.GetAll(userId).Length);
        Assert.AreEqual(100m, shopping.GetAll(userId).Single(i => i.Name == "Ovseni kosmiči").Quantity);
    }

    /// <summary>
    /// Že kupljen artikel se ne združi; doda se nov artikel.
    /// </summary>
    [TestMethod]
    public void Test_AddRecipe_PurchasedItemIsNotMerged()
    {
        var (service, shopping, _) = Create();
        var userId = Guid.NewGuid();

        service.AddRecipe(userId, "overnight-oats", 1);
        var banana = shopping.GetAll(userId).Single(i => i.Name == "Banana");
        shopping.SetPurchased(userId, banana.Id, true);

        var result = service.AddRecipe(userId, "overnight-oats", 1)!;

        Assert.AreEqual(1, result.Added.Length);
        Assert.AreEqual("Banana", result.Added[0].Name);
        Assert.AreEqual(4, shopping.GetAll(userId).Length);
    }

    /// <summary>
    /// Neobstoječ recept vrne null.
    /// </summary>
    [TestMethod]
    public void Test_AddRecipe_UnknownRecipe_ReturnsNull()
    {
        var (service, _, _) = Create();
        Assert.IsNull(service.AddRecipe(Guid.NewGuid(), "missing", 1));
    }

    /// <summary>
    /// Iz načrta obrokov se na seznam dodajo združene sestavine vseh receptov v obdobju.
    /// </summary>
    [TestMethod]
    public void Test_AddMealPlan_CombinesAllPlannedRecipes()
    {
        var (service, shopping, mealPlan) = Create();
        var userId = Guid.NewGuid();

        mealPlan.Add(userId, Monday, MealType.Breakfast, "overnight-oats", 1);
        mealPlan.Add(userId, Monday.AddDays(1), MealType.Breakfast, "overnight-oats", 1);
        mealPlan.Add(userId, Monday.AddDays(1), MealType.Lunch, "chicken-rice", 2);
        mealPlan.Add(userId, Monday.AddDays(20), MealType.Lunch, "chicken-rice", 2);

        var result = service.AddMealPlan(userId, Monday, Monday.AddDays(6));

        Assert.AreEqual(6, result.IngredientCount);
        Assert.AreEqual(6, shopping.GetAll(userId).Length);
        Assert.AreEqual(100m, shopping.GetAll(userId).Single(i => i.Name == "Ovseni kosmiči").Quantity);
        Assert.AreEqual(300m, shopping.GetAll(userId).Single(i => i.Name == "Piščančje prsi").Quantity);
        Assert.IsNull(shopping.GetAll(userId)[0].RecipeId);
    }
}
