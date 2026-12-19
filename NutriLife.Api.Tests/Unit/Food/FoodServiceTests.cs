using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za FoodService: katalog in iskanje živil (US07).
/// </summary>
[TestClass]
public class FoodServiceTests
{
    /// <summary>
    /// Iskanje brez filtrov vrne vsa vnaprej pripravljena živila (US07).
    /// </summary>
    [TestMethod]
    public void Test_Search_WithoutFilters_ShouldReturnSeededFoods()
    {
        var service = new FoodService();

        var results = service.Search(null, null);

        Assert.IsTrue(results.Length >= 5);
    }

    /// <summary>
    /// Iskanje po imenu ne loči velikih in malih črk.
    /// </summary>
    [TestMethod]
    public void Test_Search_ByQuery_ShouldMatchCaseInsensitive()
    {
        var service = new FoodService();

        var results = service.Search("riž", null);

        Assert.AreEqual(1, results.Length);
        Assert.IsTrue(results[0].Name.Contains("riž", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Iskanje po kategoriji in imenu hkrati.
    /// </summary>
    [TestMethod]
    public void Test_Search_ByCategoryAndQuery_ShouldFilterProperly()
    {
        var service = new FoodService();

        var results = service.Search("ba", "Sadje");

        Assert.AreEqual(1, results.Length);
        Assert.AreEqual("Banana", results[0].Name);
    }

    /// <summary>
    /// Dodano živilo se lahko poišče po ID-ju.
    /// </summary>
    [TestMethod]
    public void Test_AddAndGetById_ShouldStoreAndRetrieveFood()
    {
        var service = new FoodService();

        var added = service.Add("Skuta (lahka)", "Jajca in mlečni izdelki", 85, 12.0, 3.5, 2.0);
        var fetched = service.GetById(added.Id);

        Assert.IsNotNull(fetched);
        Assert.AreEqual("Skuta (lahka)", fetched!.Name);
        Assert.AreEqual(85, fetched.CaloriesPer100g);
    }
}
