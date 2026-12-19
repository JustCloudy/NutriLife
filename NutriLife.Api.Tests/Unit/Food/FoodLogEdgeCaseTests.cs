using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Robni primeri za FoodLogService (US08, US09).
/// </summary>
[TestClass]
public class FoodLogEdgeCaseTests
{
    /// <summary>
    /// Uporabnik brez vnosov dobi prazen seznam (ne null in ne izjemo).
    /// </summary>
    [TestMethod]
    public void Test_GetEntries_UnknownUser_ReturnsEmpty()
    {
        Assert.AreEqual(0, new FoodLogService().GetEntries(Guid.NewGuid()).Length);
    }

    /// <summary>
    /// Vnos v dnevnik mora shraniti ID uporabnika, da se dnevniki različnih uporabnikov ne mešajo.
    /// </summary>
    [TestMethod]
    public void Test_AddEntry_StoresUserId()
    {
        var userId = Guid.NewGuid();

        var entry = new FoodLogService().AddEntry(
            userId, null, "Jabolko", 150, new DateOnly(2026, 12, 1), MealType.Snack, 52, 0.3, 14, 0.2);

        Assert.AreEqual(userId, entry.UserId);
        Assert.AreEqual(78, entry.Calories, 0.01);
    }
}
