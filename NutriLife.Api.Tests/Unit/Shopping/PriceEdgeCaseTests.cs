using Microsoft.VisualStudio.TestTools.UnitTesting;
using NutriLife.Api;

/// <summary>
/// Robni primer za PriceService (US26): izdelek, za katerega v testnih podatkih ni nobene cene.
/// </summary>
[TestClass]
public class PriceEdgeCaseTests
{
    /// <summary>
    /// Izdelek brez cen mora vrniti prazno primerjavo (brez najcenejše trgovine in prihranka),
    /// v pregledu vseh izdelkov pa se ne sme pojaviti.
    /// </summary>
    [TestMethod]
    public void Test_Compare_ProductWithoutPrices_ReturnsEmptyComparison()
    {
        var directory = Path.Combine(Path.GetTempPath(), "NutriLife.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, "nutrilife.json");

        // Shramba z enim samim izdelkom, ki nima cene v nobeni trgovini
        File.WriteAllText(file, """
            {
              "products": [
                {
                  "id": "tea",
                  "name": "Čaj",
                  "unit": "g",
                  "per100Grams": { "calories": 1, "proteinGrams": 0, "carbohydrateGrams": 0, "fatGrams": 0 },
                  "tags": []
                }
              ]
            }
            """);

        var day = new DateOnly(2026, 12, 1);
        var service = new PriceService(new NutriLifeStore(file), day);

        var comparison = service.Compare("tea", day)!;
        Assert.AreEqual(0, comparison.Quotes.Length);
        Assert.IsNull(comparison.Cheapest);
        Assert.IsNull(comparison.SavingsVsMostExpensive);
        Assert.AreEqual(0, service.CompareAll(day).Length);

        Directory.Delete(directory, recursive: true);
    }
}
