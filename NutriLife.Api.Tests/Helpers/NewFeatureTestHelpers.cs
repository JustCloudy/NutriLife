using NutriLife.Api;

/// <summary>
/// Pomožne metode za unit teste: testna shramba receptov in nastavitev dnevnega cilja.
/// </summary>
internal static class NewFeatureTestHelpers
{
    public static NutriLifeStore CreateStore()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "NutriLife.Tests",
            Guid.NewGuid().ToString("N") + ".json");

        return new NutriLifeStore(path);
    }

    public static void SetCalorieTarget(DailyTargetService targets, Guid userId, int calories)
    {
        targets.Save(userId, new DailyTargetCalculation(0, 0, calories, 150, 200, 60), "Manual");
    }
}
