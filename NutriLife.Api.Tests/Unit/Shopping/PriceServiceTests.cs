using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Unit testi za PriceService: cene in akcijske ponudbe (US26).
/// </summary>
[TestClass]
public class PriceServiceTests
{
    private static readonly DateOnly SeedDate = new(2026, 12, 6);

    private static PriceService Create() => new(NewFeatureTestHelpers.CreateStore(), SeedDate);

    /// <summary>
    /// Primerjava cen upošteva aktivno akcijo in najde najcenejšo trgovino.
    /// </summary>
    [TestMethod]
    public void Test_Compare_UsesPromotionPrice()
    {
        var result = Create().Compare("milk", SeedDate)!;

        Assert.AreEqual("Mleko", result.ProductName);
        Assert.AreEqual(3, result.Quotes.Length);
        Assert.AreEqual("Trgovina B", result.Cheapest!.Store);
        Assert.AreEqual(0.87m, result.Cheapest.CurrentPrice);
        Assert.IsTrue(result.Cheapest.OnPromotion);
        Assert.AreEqual(0.42m, result.SavingsVsMostExpensive!.Value);
    }

    /// <summary>
    /// Pretečena akcija se ne upošteva.
    /// </summary>
    [TestMethod]
    public void Test_Compare_ExpiredPromotionIsIgnored()
    {
        var result = Create().Compare("broccoli", SeedDate)!;

        Assert.AreEqual("Trgovina B", result.Cheapest!.Store);
        Assert.AreEqual(3.29m, result.Cheapest.CurrentPrice);
        Assert.IsFalse(result.Cheapest.OnPromotion);
        Assert.IsNull(result.Cheapest.DiscountPercent);
    }

    /// <summary>
    /// Neznan izdelek vrne null.
    /// </summary>
    [TestMethod]
    public void Test_Compare_UnknownProduct_ReturnsNull()
    {
        Assert.IsNull(Create().Compare("missing", SeedDate));
    }

    /// <summary>
    /// Pregled vrne vse izdelke, ki imajo cene.
    /// </summary>
    [TestMethod]
    public void Test_CompareAll_ReturnsEveryPricedProduct()
    {
        var service = Create();

        Assert.AreEqual(6, service.CompareAll(SeedDate).Length);
        Assert.AreEqual(18, service.GetAllPrices().Count);
    }

    /// <summary>
    /// Seznam akcij vsebuje samo trenutno veljavne, razvrščene po popustu.
    /// </summary>
    [TestMethod]
    public void Test_GetActiveOffers_OnlyCurrentPromotions()
    {
        var service = Create();

        var offers = service.GetActiveOffers(SeedDate);
        Assert.AreEqual(4, offers.Length);
        Assert.AreEqual(30m, offers[0].DiscountPercent);
        Assert.AreEqual("Ovseni kosmiči", offers[0].ProductName);

        Assert.AreEqual(0, service.GetActiveOffers(SeedDate.AddDays(30)).Length);
    }

    /// <summary>
    /// Ocena nakupovalnega seznama najde najcenejšo trgovino in izpusti kupljene artikle.
    /// </summary>
    [TestMethod]
    public void Test_EstimateShoppingList_FindsCheapestStore()
    {
        var shopping = new ShoppingService();
        var userId = Guid.NewGuid();
        shopping.Add(userId, "Mleko", 2, "l", null);
        shopping.Add(userId, "Banana", 1000, "g", null);
        shopping.Add(userId, "Žvečilni gumi", 1, "kos", null);
        var bought = shopping.Add(userId, "Riž", 1, "kg", null);
        shopping.SetPurchased(userId, bought.Id, true);

        var estimate = Create().EstimateShoppingList(shopping.GetAll(userId), SeedDate);

        Assert.AreEqual(3, estimate.Items.Length);
        Assert.AreEqual(2, estimate.PricedItems);
        Assert.AreEqual(3.23m, estimate.CheapestMixedTotal);
        Assert.AreEqual("Trgovina B", estimate.CheapestSingleStore);
        Assert.AreEqual(3.53m, estimate.StoreTotals[0].Total);
        Assert.IsNull(estimate.Items.Single(i => i.Name == "Žvečilni gumi").EstimatedCost);
        Assert.IsTrue(estimate.IsSampleData);
    }

    /// <summary>
    /// Prazen seznam ima strošek 0 in brez najcenejše trgovine.
    /// </summary>
    [TestMethod]
    public void Test_EstimateShoppingList_Empty()
    {
        var estimate = Create().EstimateShoppingList(Array.Empty<ShoppingItem>(), SeedDate);

        Assert.AreEqual(0, estimate.PricedItems);
        Assert.IsNull(estimate.CheapestSingleStore);
        Assert.AreEqual(0m, estimate.CheapestMixedTotal);
    }

    /// <summary>
    /// Pretvorba količin v kg ali l (g, ml, dag, kg, l, neznana enota).
    /// </summary>
    [TestMethod]
    public void Test_ToPriceUnits()
    {
        Assert.AreEqual(0.5m, PriceService.ToPriceUnits(500, "g")!.Value);
        Assert.AreEqual(0.25m, PriceService.ToPriceUnits(250, "ml")!.Value);
        Assert.AreEqual(0.5m, PriceService.ToPriceUnits(50, "dag")!.Value);
        Assert.AreEqual(2m, PriceService.ToPriceUnits(2, "KG")!.Value);
        Assert.IsNull(PriceService.ToPriceUnits(1, "kos"));
        Assert.IsNull(PriceService.ToPriceUnits(1, null));
    }
}
