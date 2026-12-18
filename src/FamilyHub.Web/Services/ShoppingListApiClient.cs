using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FamilyHub.Web.Services.Families;

namespace FamilyHub.Web.Services;

public sealed class ShoppingListApiClient(IFamilyDataClientFactory factory)
{
    public async Task<ShoppingListDto?> GetAsync(int year, int week)
    {
        using var client = await factory.CreateAsync();
        using var response = await client.GetAsync(Path(year, week));
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        return await ReadListAsync(response);
    }

    public async Task<ShoppingListDto> GenerateAsync(int year, int week)
    {
        using var client = await factory.CreateAsync();
        using var response = await client.PostAsync(Path(year, week) + "/generate", null);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new ShoppingListApiException("Für diese Woche gibt es noch keinen Wochenplan.");

        return await ReadListAsync(response);
    }

    public async Task<ShoppingListDto> AddItemAsync(int year, int week, string name)
    {
        using var client = await factory.CreateAsync();
        using var response = await client.PostAsJsonAsync(Path(year, week) + "/items", new { name });
        return await ReadListAsync(response);
    }

    public async Task<ShoppingListDto> SetCompletedAsync(int year, int week, Guid id, bool isCompleted)
    {
        using var client = await factory.CreateAsync();
        using var response = await client.PutAsJsonAsync(Path(year, week) + $"/items/{id}",
            new { isCompleted });
        return await ReadListAsync(response);
    }

    public async Task DeleteItemAsync(int year, int week, Guid id)
    {
        using var client = await factory.CreateAsync();
        using var response = await client.DeleteAsync(Path(year, week) + $"/items/{id}");
        await EnsureSuccessAsync(response);
    }

    private static string Path(int year, int week) => $"/api/shoppinglists/{year}/{week}";

    private static async Task<ShoppingListDto> ReadListAsync(HttpResponseMessage response)
    {
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<ShoppingListDto>()
            ?? throw new ShoppingListApiException("Die API hat keine Einkaufsliste zurückgegeben.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return;

        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new ShoppingListApiException("Der Eintrag wurde nicht gefunden. Bitte aktualisieren.");

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            try
            {
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                if (document.RootElement.ValueKind == JsonValueKind.Object &&
                    document.RootElement.TryGetProperty("message", out var message) &&
                    message.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(message.GetString()))
                {
                    throw new ShoppingListApiException(message.GetString()!);
                }
            }
            catch (JsonException)
            {
                // Unexpected response format: use a generic error message below.
            }
        }

        throw new ShoppingListApiException($"Die Anfrage ist fehlgeschlagen (HTTP {(int)response.StatusCode}).");
    }
}

public sealed class ShoppingListApiException(string message) : Exception(message) { }

public sealed record ShoppingListDto(Guid Id, int Year, int CalendarWeek,
    IReadOnlyList<ShoppingListItemDto> Items);

public sealed record ShoppingListItemDto(Guid Id, string Name, bool IsCompleted, string Source);
