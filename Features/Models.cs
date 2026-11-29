namespace NutriLife.Api;

public enum DietaryGoal
{
    LoseWeight,
    MaintainWeight,
    GainMuscle
}

public sealed record Nutrition(
    decimal Calories,
    decimal ProteinGrams,
    decimal CarbohydrateGrams,
    decimal FatGrams)
{
    public static Nutrition Zero { get; } = new(0, 0, 0, 0);

    public Nutrition Add(Nutrition other) => new(
        Calories + other.Calories,
        ProteinGrams + other.ProteinGrams,
        CarbohydrateGrams + other.CarbohydrateGrams,
        FatGrams + other.FatGrams);

    public Nutrition Subtract(Nutrition other) => new(
        Calories - other.Calories,
        ProteinGrams - other.ProteinGrams,
        CarbohydrateGrams - other.CarbohydrateGrams,
        FatGrams - other.FatGrams);

    public Nutrition Scale(decimal factor) => new(
        Calories * factor,
        ProteinGrams * factor,
        CarbohydrateGrams * factor,
        FatGrams * factor);

    public bool IsNonNegative => Calories >= 0
        && ProteinGrams >= 0
        && CarbohydrateGrams >= 0
        && FatGrams >= 0;
}

public sealed record Product(
    string Id,
    string Name,
    string Unit,
    Nutrition Per100Grams,
    IReadOnlyList<string> Tags);

public sealed record RecipeIngredient(string ProductId, decimal Grams);

public sealed record Recipe(
    string Id,
    string Name,
    string Description,
    int Servings,
    IReadOnlyList<string> Tags,
    IReadOnlyList<RecipeIngredient> Ingredients);

public sealed record UserGoal(string UserId, DietaryGoal Goal);

public sealed record DailyTarget(string UserId, Nutrition Target);

public sealed record FoodIntake(
    string Id,
    string UserId,
    string ProductId,
    DateOnly Date,
    decimal Grams,
    Nutrition Nutrition);

public sealed record GoalRequest(DietaryGoal Goal);

public sealed record TargetRequest(Nutrition Target);

public sealed record IntakeRequest(string ProductId, DateOnly Date, decimal Grams);

public sealed record RemainingNutrition(DateOnly Date, Nutrition Target, Nutrition Consumed, Nutrition Remaining);

public sealed record ApiError(string Error);

public sealed record NutritionWithServing(int Servings, Nutrition PerServing, Nutrition WholeRecipe);
