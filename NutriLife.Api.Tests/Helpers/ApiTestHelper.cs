using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NutriLife.Api.Tests.Integration;

/// <summary>
/// Pomožne metode za integracijske teste: registracija s prijavo in pošiljanje HTTP zahtev.
/// </summary>
internal static class ApiTestHelper
{
    public const string Password = "geslo123";

    public static readonly JsonSerializerOptions Json = CreateJsonOptions();

    // Registrira novega uporabnika in vrne njegov Bearer zeton
    public static async Task<string> RegisterAndLoginAsync(HttpClient client)
    {
        var name = "u" + Guid.NewGuid().ToString("N")[..10];

        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { username = name, email = name + "@test.si", password = Password });
        Assert.AreEqual(HttpStatusCode.Created, register.StatusCode);

        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { emailOrUsername = name, password = Password });
        Assert.AreEqual(HttpStatusCode.OK, login.StatusCode);

        var body = await login.Content.ReadFromJsonAsync<JsonElement>(Json);
        return body.GetProperty("token").GetString()!;
    }

    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        string? token = null,
        object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);

        if (body is not null)
            request.Content = JsonContent.Create(body, options: Json);

        if (token is not null)
            request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);

        return await client.SendAsync(request);
    }

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        return await response.Content.ReadFromJsonAsync<JsonElement>(Json);
    }

    // Poslje zahtevo in preveri pricakovano statusno kodo
    public static async Task<JsonElement?> ExpectAsync(
        HttpClient client,
        HttpStatusCode expected,
        HttpMethod method,
        string url,
        string? token = null,
        object? body = null)
    {
        var response = await SendAsync(client, method, url, token, body);
        Assert.AreEqual(expected, response.StatusCode, $"{method} {url}");

        var text = await response.Content.ReadAsStringAsync();
        return string.IsNullOrWhiteSpace(text)
            ? null
            : JsonSerializer.Deserialize<JsonElement>(text, Json);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
