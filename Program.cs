using NutriLife.Api;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

var dataFile = builder.Configuration["Data:FilePath"]
    ?? Path.Combine(AppContext.BaseDirectory, "data", "nutrilife.json");

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Components ??= new Microsoft.OpenApi.OpenApiComponents();

        document.Components.SecuritySchemes ??=
            new Dictionary<string, Microsoft.OpenApi.IOpenApiSecurityScheme>();

        document.Components.SecuritySchemes["Bearer"] =
            new Microsoft.OpenApi.OpenApiSecurityScheme
            {
                Type = Microsoft.OpenApi.SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Vnesi svoj Bearer token."
            };

        // Vsi endpointi uporabljajo Bearer zeton: Swagger ga bo poslal pri vsaki zahtevi
        document.Security ??= new List<Microsoft.OpenApi.OpenApiSecurityRequirement>();
        document.Security.Add(new Microsoft.OpenApi.OpenApiSecurityRequirement
        {
            [new Microsoft.OpenApi.OpenApiSecuritySchemeReference("Bearer", document)] = []
        });

        return Task.CompletedTask;
    });
});

builder.Services.AddSingleton<AuthService>();
builder.Services.AddSingleton<WaterService>();
builder.Services.AddSingleton<WeightService>();
builder.Services.AddSingleton<ReminderService>();
builder.Services.AddSingleton<ShoppingService>();
builder.Services.AddSingleton<ActivityCalorieService>();
builder.Services.AddSingleton<NutritionGoalService>();
builder.Services.AddSingleton<DailyTargetService>();
builder.Services.AddSingleton<StepService>();
builder.Services.AddSingleton<ActivityLogService>();
builder.Services.AddSingleton<ProfileService>();
builder.Services.AddSingleton<ActivityLevelService>();
builder.Services.AddSingleton<DietaryRestrictionsService>();
builder.Services.AddSingleton<FoodService>();
builder.Services.AddSingleton<FoodLogService>();

builder.Services.AddSingleton(new NutriLifeStore(dataFile));
// Nove uporabniske zgodbe: US12, US16, US18, US19, US21, US25, US26, US36
builder.Services.AddSingleton<FoodHistoryService>();
builder.Services.AddSingleton<EnergyBalanceService>();
builder.Services.AddSingleton<RecipeDiscoveryService>();
builder.Services.AddSingleton<MealPlanService>();
builder.Services.AddSingleton<RecipeShoppingService>();
builder.Services.AddSingleton(sp => new PriceService(
    sp.GetRequiredService<NutriLifeStore>(),
    DateOnly.FromDateTime(DateTime.UtcNow)));

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.MapOpenApi();

app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint(
        "/openapi/v1.json",
        "NutriLife API v1");
});

app.UseHttpsRedirection();

app.MapNutriLifeEndpoints();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild",
    "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();

    return forecast;
})
.WithName("GetWeatherForecast");

app.MapAuthEndpoints();
app.MapWaterEndpoints();
app.MapWeightEndpoints();
app.MapReminderEndpoints();
app.MapShoppingEndpoints();
app.MapActivityCalorieEndpoints();
app.MapNutritionGoalEndpoints();
app.MapDailyTargetEndpoints();
app.MapStepEndpoints();
app.MapActivityLogEndpoints();
app.MapProfileEndpoints();
app.MapActivityLevelEndpoints();
app.MapDietaryRestrictionsEndpoints();
app.MapFoodEndpoints();
app.MapFoodLogEndpoints();

// Če imaš FoodNutritionEndpoints.cs in metodo MapFoodNutritionEndpoints:
app.MapFoodNutritionEndpoints();

app.MapFoodHistoryEndpoints();        // US12
app.MapEnergyBalanceEndpoints();      // US25
app.MapRecipeDiscoveryEndpoints();    // US16, US18
app.MapMealPlanEndpoints();           // US19, US36
app.MapRecipeShoppingEndpoints();     // US21
app.MapPriceEndpoints();              // US26

app.Run();

public partial class Program { }

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
