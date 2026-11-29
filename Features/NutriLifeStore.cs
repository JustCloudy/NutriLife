using System.Text.Json;
using System.Text.Json.Serialization;

namespace NutriLife.Api;

public sealed class NutriLifeStore
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private readonly string _filePath;
    private readonly object _gate = new();
    private StoreData _data;

    public NutriLifeStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = Path.GetFullPath(filePath);
        _data = LoadOrSeed();
    }

    public IReadOnlyList<Product> GetProducts() => Read(data => data.Products.ToArray());

    public Product? GetProduct(string id) => Read(data =>
        data.Products.FirstOrDefault(product => IdEquals(product.Id, id)));

    public IReadOnlyList<Recipe> GetRecipes(string? query, string? ingredient, string? restriction) => Read(data =>
    {
        IEnumerable<Recipe> recipes = data.Recipes;

        if (!string.IsNullOrWhiteSpace(query))
        {
            recipes = recipes.Where(recipe => recipe.Name.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(ingredient))
        {
            recipes = recipes.Where(recipe => recipe.Ingredients.Any(item =>
            {
                var product = data.Products.FirstOrDefault(candidate => IdEquals(candidate.Id, item.ProductId));
                return product is not null && product.Name.Contains(ingredient.Trim(), StringComparison.OrdinalIgnoreCase);
            }));
        }

        if (!string.IsNullOrWhiteSpace(restriction))
        {
            recipes = recipes.Where(recipe => recipe.Tags.Contains(restriction.Trim(), StringComparer.OrdinalIgnoreCase));
        }

        return recipes.OrderBy(recipe => recipe.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    });

    public Recipe? GetRecipe(string id) => Read(data =>
        data.Recipes.FirstOrDefault(recipe => IdEquals(recipe.Id, id)));

    public NutritionWithServing? GetRecipeNutrition(string id, int servings)
    {
        if (servings <= 0)
        {
            return null;
        }

        return Read(data =>
        {
            var recipe = data.Recipes.FirstOrDefault(candidate => IdEquals(candidate.Id, id));
            if (recipe is null || recipe.Servings <= 0)
            {
                return null;
            }

            var wholeRecipe = recipe.Ingredients.Aggregate(Nutrition.Zero, (total, ingredient) =>
            {
                var product = data.Products.FirstOrDefault(candidate => IdEquals(candidate.Id, ingredient.ProductId));
                return product is null
                    ? total
                    : total.Add(product.Per100Grams.Scale(ingredient.Grams / 100m));
            }).Scale(servings / (decimal)recipe.Servings);

            return new NutritionWithServing(servings, wholeRecipe.Scale(1m / servings), wholeRecipe);
        });
    }

    public bool SetGoal(string userId, DietaryGoal goal)
    {
        if (string.IsNullOrWhiteSpace(userId) || !Enum.IsDefined(goal))
        {
            return false;
        }

        Write(data =>
        {
            data.Goals.RemoveAll(item => IdEquals(item.UserId, userId));
            data.Goals.Add(new UserGoal(userId.Trim(), goal));
        });
        return true;
    }

    public UserGoal? GetGoal(string userId) => Read(data =>
        data.Goals.FirstOrDefault(item => IdEquals(item.UserId, userId)));

    public bool SetFavorite(string userId, string recipeId, bool favorite)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return false;
        }

        return Write(data =>
        {
            if (!data.Recipes.Any(recipe => IdEquals(recipe.Id, recipeId)))
            {
                return false;
            }

            var existing = data.Favorites.FirstOrDefault(item =>
                IdEquals(item.UserId, userId) && IdEquals(item.RecipeId, recipeId));

            if (favorite && existing is null)
            {
                data.Favorites.Add(new Favorite(userId.Trim(), recipeId));
            }
            else if (!favorite && existing is not null)
            {
                data.Favorites.Remove(existing);
            }

            return true;
        });
    }

    public IReadOnlyList<Recipe> GetFavorites(string userId) => Read(data =>
        data.Favorites
            .Where(favorite => IdEquals(favorite.UserId, userId))
            .Select(favorite => data.Recipes.FirstOrDefault(recipe => IdEquals(recipe.Id, favorite.RecipeId)))
            .Where(recipe => recipe is not null)
            .Cast<Recipe>()
            .OrderBy(recipe => recipe.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray());

    public bool SetDailyTarget(string userId, Nutrition target)
    {
        if (string.IsNullOrWhiteSpace(userId) || !target.IsNonNegative)
        {
            return false;
        }

        Write(data =>
        {
            data.Targets.RemoveAll(item => IdEquals(item.UserId, userId));
            data.Targets.Add(new DailyTarget(userId.Trim(), target));
        });
        return true;
    }

    public FoodIntake? AddIntake(string userId, IntakeRequest request)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(request.ProductId) || request.Grams <= 0)
        {
            return null;
        }

        return Write(data =>
        {
            var product = data.Products.FirstOrDefault(candidate => IdEquals(candidate.Id, request.ProductId));
            if (product is null)
            {
                return null;
            }

            var intake = new FoodIntake(
                Guid.NewGuid().ToString("N"),
                userId.Trim(),
                product.Id,
                request.Date,
                request.Grams,
                product.Per100Grams.Scale(request.Grams / 100m));
            data.Intakes.Add(intake);
            return intake;
        });
    }

    public RemainingNutrition? GetRemaining(string userId, DateOnly date) => Read(data =>
    {
        var target = data.Targets.FirstOrDefault(item => IdEquals(item.UserId, userId));
        if (target is null)
        {
            return null;
        }

        var consumed = data.Intakes
            .Where(item => IdEquals(item.UserId, userId) && item.Date == date)
            .Aggregate(Nutrition.Zero, (total, intake) => total.Add(intake.Nutrition));

        return new RemainingNutrition(date, target.Target, consumed, target.Target.Subtract(consumed));
    });

    private T Read<T>(Func<StoreData, T> reader)
    {
        lock (_gate)
        {
            return reader(_data);
        }
    }

    private T Write<T>(Func<StoreData, T> writer)
    {
        lock (_gate)
        {
            var result = writer(_data);
            Save(_data);
            return result;
        }
    }

    private void Write(Action<StoreData> writer) => Write(data =>
    {
        writer(data);
        return true;
    });

    private StoreData LoadOrSeed()
    {
        if (File.Exists(_filePath))
        {
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<StoreData>(json, JsonOptions) ?? StoreData.CreateSeed();
        }

        var seeded = StoreData.CreateSeed();
        Save(seeded);
        return seeded;
    }

    private void Save(StoreData data)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = _filePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(data, JsonOptions));
        File.Move(temporaryPath, _filePath, overwrite: true);
    }

    private static bool IdEquals(string? left, string? right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private sealed record Favorite(string UserId, string RecipeId);

    private sealed class StoreData
    {
        public List<Product> Products { get; init; } = [];
        public List<Recipe> Recipes { get; init; } = [];
        public List<UserGoal> Goals { get; init; } = [];
        public List<DailyTarget> Targets { get; init; } = [];
        public List<Favorite> Favorites { get; init; } = [];
        public List<FoodIntake> Intakes { get; init; } = [];

        public static StoreData CreateSeed() => new()
        {
            Products =
            [
                new Product("oats", "Ovseni kosmiči", "g", new Nutrition(389, 16.9m, 66.3m, 6.9m), ["vegetarian", "vegan"]),
                new Product("milk", "Mleko", "ml", new Nutrition(61, 3.2m, 4.8m, 3.3m), ["vegetarian", "contains-dairy"]),
                new Product("banana", "Banana", "g", new Nutrition(89, 1.1m, 22.8m, 0.3m), ["vegetarian", "vegan"]),
                new Product("chicken", "Piščančje prsi", "g", new Nutrition(165, 31, 0, 3.6m), ["gluten-free", "high-protein"]),
                new Product("rice", "Riž", "g", new Nutrition(130, 2.7m, 28, 0.3m), ["gluten-free", "vegan"]),
                new Product("broccoli", "Brokoli", "g", new Nutrition(34, 2.8m, 6.6m, 0.4m), ["vegetarian", "vegan", "gluten-free"])
            ],
            Recipes =
            [
                new Recipe("overnight-oats", "Ovsena kaša z banano", "Preprosta ovsena kaša z mlekom in banano.", 1, ["vegetarian"],
                [new RecipeIngredient("oats", 50), new RecipeIngredient("milk", 150), new RecipeIngredient("banana", 80)]),
                new Recipe("chicken-rice", "Piščanec z rižem in brokolijem", "Piščanec, riž in brokoli.", 2, ["gluten-free", "high-protein"],
                [new RecipeIngredient("chicken", 300), new RecipeIngredient("rice", 160), new RecipeIngredient("broccoli", 200)])
            ]
        };
    }
}
