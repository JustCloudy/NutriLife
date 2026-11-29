using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class FoodServiceTests
{
    [TestMethod]
    public void Search_WithoutFilters_ShouldReturnSeededFoods()
    {
        var service = new FoodService();

        var results = service.Search(null, null);

        Assert.IsTrue(results.Length >= 5);
    }

    [TestMethod]
    public void Search_ByQuery_ShouldMatchCaseInsensitive()
    {
        var service = new FoodService();

        var results = service.Search("riž", null);

        Assert.AreEqual(1, results.Length);
        Assert.IsTrue(results[0].Name.Contains("riž", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void Search_ByCategoryAndQuery_ShouldFilterProperly()
    {
        var service = new FoodService();

        var results = service.Search("ba", "Sadje");

        Assert.AreEqual(1, results.Length);
        Assert.AreEqual("Banana", results[0].Name);
    }

    [TestMethod]
    public void AddAndGetById_ShouldStoreAndRetrieveFood()
    {
        var service = new FoodService();

        var added = service.Add("Skuta (lahka)", "Jajca in mlečni izdelki", 85, 12.0, 3.5, 2.0);
        var fetched = service.GetById(added.Id);

        Assert.IsNotNull(fetched);
        Assert.AreEqual("Skuta (lahka)", fetched!.Name);
        Assert.AreEqual(85, fetched.CaloriesPer100g);
    }
}