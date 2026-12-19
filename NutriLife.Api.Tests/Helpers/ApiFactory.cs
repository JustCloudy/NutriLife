using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace NutriLife.Api.Tests;

/// <summary>
/// Testni strežnik (WebApplicationFactory) z ločeno datoteko podatkov za vsak test.
/// </summary>
internal sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _environment;

    public string DataDirectory { get; } = Path.Combine(Path.GetTempPath(), "NutriLife.Api.Tests", Guid.NewGuid().ToString("N"));

    public ApiFactory(string environment = "Production") => _environment = environment;

    public HttpClient CreateApiClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost")
    });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<NutriLifeStore>();
            services.AddSingleton(new NutriLifeStore(Path.Combine(DataDirectory, "nutrilife.json")));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(DataDirectory))
        {
            Directory.Delete(DataDirectory, recursive: true);
        }
    }
}
