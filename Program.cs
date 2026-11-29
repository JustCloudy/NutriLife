using NutriLife.Api;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
var dataFile = builder.Configuration["Data:FilePath"]
    ?? Path.Combine(AppContext.BaseDirectory, "data", "nutrilife.json");

builder.Services.AddSingleton(new NutriLifeStore(dataFile));
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();
app.MapNutriLifeEndpoints();
app.Run();

public partial class Program { }
