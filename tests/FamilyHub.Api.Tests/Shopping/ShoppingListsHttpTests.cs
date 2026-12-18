using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FamilyHub.Api.Tests.Identity;
using FamilyHub.Application.Families;
using System.Net.Http.Json;
using FamilyHub.Api.Controllers;
using FamilyHub.Domain.Meals;
using FamilyHub.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyHub.Api.Tests.Shopping;

public sealed class ShoppingListsHttpTests : IDisposable, IAsyncLifetime
{
    private const string Week = "/api/shoppinglists/2026/40";
    private readonly AuthApiFactory _factory = new();
    private Guid _familyId;
    private readonly HttpClient _client;

    public ShoppingListsHttpTests()
    {
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        // Fail closed rather than touching any real database.
        if (!db.Database.IsSqlite())
            throw new InvalidOperationException("The HTTP tests must use SQLite.");
        db.Database.EnsureCreated();
    }

    public async Task InitializeAsync()
    {
        const string email = "shopping@example.test";
        const string password = "local shopping test passphrase";
        using var registration = await _client.PostAsJsonAsync("/api/auth/register", new { email, password });
        Assert.Equal(HttpStatusCode.OK, registration.StatusCode);
        using var confirmation = await _client.GetAsync(_factory.Emails.ConfirmationLink(email));
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        using var login = await _client.PostAsJsonAsync("/api/auth/login?useCookies=false", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var tokens = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", tokens.RootElement.GetProperty("accessToken").GetString());
        using var creation = await _client.PostAsJsonAsync("/api/families", new { name = "Shopping tests" });
        Assert.Equal(HttpStatusCode.Created, creation.StatusCode);
        var family = Assert.IsType<FamilySummary>(await creation.Content.ReadFromJsonAsync<FamilySummary>());
        _familyId = family.Id;
        _client.DefaultRequestHeaders.Add("X-Family-Id", _familyId.ToString("D"));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Get_MissingList_Returns404()
    {
        using var response = await _client.GetAsync(Week);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Generate_MissingMealPlan_Returns404()
    {
        using var response = await _client.PostAsync(Week + "/generate", null);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AddItem_AndReadBack_ReturnsJsonAndPersists()
    {
        var list = await AddItem(" Milch ");
        var item = Assert.Single(list.Items);
        Assert.Equal("Milch", item.Name);
        Assert.Equal("Manual", item.Source);
        Assert.Equal(2026, list.Year);
        Assert.Equal(40, list.CalendarWeek);
        var duplicate = await AddItem("MILCH");
        Assert.Equal(item.Id, Assert.Single(duplicate.Items).Id);
        using var get = await _client.GetAsync(Week);
        Assert.Equal(list.Id, (await Read(get)).Id);
    }

    [Fact]
    public async Task CompleteReopenDelete_UpdatesPersistedItem()
    {
        var id = Assert.Single((await AddItem("Brot")).Items).Id;
        using var completed = await _client.PutAsJsonAsync(Week + $"/items/{id}", new { isCompleted = true });
        Assert.True(Assert.Single((await Read(completed)).Items).IsCompleted);
        using var reopened = await _client.PutAsJsonAsync(Week + $"/items/{id}", new { isCompleted = false });
        Assert.False(Assert.Single((await Read(reopened)).Items).IsCompleted);
        using var deleted = await _client.DeleteAsync(Week + $"/items/{id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        using var get = await _client.GetAsync(Week);
        Assert.Empty((await Read(get)).Items);
    }

    [Fact]
    public async Task Generate_UsesMealPlanAndPreservesManualItems()
    {
        await SeedMealPlan();
        await AddItem("Milch");
        using var generated = await _client.PostAsync(Week + "/generate", null);
        var list = await Read(generated);
        Assert.Equal(3, list.Items.Count);
        Assert.Contains(list.Items, x => x.Name == "Reis" && x.Source == "MealPlan");
        Assert.Contains(list.Items, x => x.Name == "Kartoffeln" && x.Source == "MealPlan");
        Assert.Contains(list.Items, x => x.Name == "Milch" && x.Source == "Manual");
        using var repeated = await _client.PostAsync(Week + "/generate", null);
        Assert.Equal(list.Id, (await Read(repeated)).Id);
        using var get = await _client.GetAsync(Week);
        Assert.Equal(3, (await Read(get)).Items.Count);
    }

    [Fact]
    public async Task UpdateOrDelete_MissingItem_Returns404()
    {
        await AddItem("Brot");
        var missing = Guid.NewGuid();
        using var update = await _client.PutAsJsonAsync(Week + $"/items/{missing}", new { isCompleted = true });
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        using var delete = await _client.DeleteAsync(Week + $"/items/{missing}");
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task InvalidPayload_Returns400()
    {
        using var blank = await _client.PostAsJsonAsync(Week + "/items", new { name = "  " });
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        using var absent = await _client.PostAsJsonAsync(Week + "/items", new { other = "Milch" });
        Assert.Equal(HttpStatusCode.BadRequest, absent.StatusCode);
        using var tooLong = await _client.PostAsJsonAsync(Week + "/items", new { name = new string('a', 201) });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        using var update = await _client.PutAsJsonAsync(Week + $"/items/{Guid.NewGuid()}", new { other = true });
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
    }

    [Theory]
    [InlineData(2025, 53)]
    [InlineData(2026, 0)]
    [InlineData(0, 1)]
    public async Task InvalidWeek_AllOperationsReturn400(int year, int week)
    {
        var path = $"/api/shoppinglists/{year}/{week}";
        var itemPath = path + $"/items/{Guid.NewGuid()}";
        using var get = await _client.GetAsync(path);
        using var generate = await _client.PostAsync(path + "/generate", null);
        using var add = await _client.PostAsJsonAsync(path + "/items", new { name = "Milch" });
        using var update = await _client.PutAsJsonAsync(itemPath, new { isCompleted = true });
        using var delete = await _client.DeleteAsync(itemPath);
        Assert.All(new[] { get, generate, add, update, delete },
            x => Assert.Equal(HttpStatusCode.BadRequest, x.StatusCode));
    }

    private async Task<ShoppingListResponse> AddItem(string name)
    {
        using var response = await _client.PostAsJsonAsync(Week + "/items", new { name });
        return await Read(response);
    }

    private static async Task<ShoppingListResponse> Read(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.IsType<ShoppingListResponse>(
            await response.Content.ReadFromJsonAsync<ShoppingListResponse>());
    }

    private async Task SeedMealPlan()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        scope.ServiceProvider.GetRequiredService<FamilyDataScope>().Establish(_familyId);
        var plan = new WeeklyMealPlan(2026, 40);
        var meal = new Meal("Hähnchen");
        meal.AddComponent(new MealComponent("Reis"));
        plan.AddMeal(new DateOnly(2026, 9, 28), meal);
        plan.Entries.Single().AddSideDish(new SideDish("Kartoffeln"));
        db.WeeklyMealPlans.Add(plan);
        await db.SaveChangesAsync();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
