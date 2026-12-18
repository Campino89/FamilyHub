using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FamilyHub.Api.Tests.Identity;
using FamilyHub.Application.Families;
using FamilyHub.Domain.Families;
using FamilyHub.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyHub.Api.Tests.Families;

public sealed class FamilyDataIsolationHttpTests : IDisposable
{
    private const string Password = "a local test passphrase";
    private readonly AuthApiFactory _factory = new();
    private readonly HttpClient _client;

    public FamilyDataIsolationHttpTests()
    {
        _client = CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        if (!db.Database.IsSqlite())
            throw new InvalidOperationException("Family tests must use SQLite.");
        db.Database.EnsureCreated();
    }


    [Fact]
    public async Task AllFiveControllers_RequireAuthentication()
    {
        foreach (var path in new[] { "/api/meals", "/api/mealcomponents", "/api/sidedishes",
            "/api/mealplans/2026/40", "/api/shoppinglists/2026/40" })
        {
            using var response = await _client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task AuthenticatedWithoutMembershipHeader_AndForeignHeader_AreRejected()
    {
        using var other = CreateClient();
        await SignInAsync(_client, "owner@example.test");
        await SignInAsync(other, "other@example.test");
        var family = await CreateFamilyAsync(_client, "Owner");
        using var noSelection = await _client.GetAsync("/api/meals");
        Assert.Equal(HttpStatusCode.Forbidden, noSelection.StatusCode);
        Select(other, family.Id);
        using var foreign = await other.GetAsync("/api/meals");
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
    }

    [Fact]
    public async Task Meals_AreIsolated_AndSameNameAllowedInDifferentFamilies()
    {
        using var other = CreateClient();
        await SetupTwoFamiliesAsync(other);
        var first = await CreateResourceAsync(_client, "/api/meals", new { name = "Pasta" });
        var second = await CreateResourceAsync(other, "/api/meals", new { name = "Pasta" });
        Assert.NotEqual(first, second);

        var firstList = await _client.GetFromJsonAsync<MealDto[]>("/api/meals");
        var secondList = await other.GetFromJsonAsync<MealDto[]>("/api/meals");
        Assert.Equal(first, Assert.Single(firstList!).Id);
        Assert.Equal(second, Assert.Single(secondList!).Id);

        using var duplicate = await _client.PostAsJsonAsync("/api/meals", new { name = "PASTA" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var foreignDelete = await _client.DeleteAsync($"/api/meals/{second}");
        Assert.Equal(HttpStatusCode.NotFound, foreignDelete.StatusCode);
        using var foreignComponents = await _client.GetAsync($"/api/meals/{second}/components");
        Assert.Equal(HttpStatusCode.NotFound, foreignComponents.StatusCode);
    }

    [Fact]
    public async Task ComponentsAndSides_CannotBeAttachedAcrossFamilies()
    {
        using var other = CreateClient();
        await SetupTwoFamiliesAsync(other);
        var meal = await CreateResourceAsync(_client, "/api/meals", new { name = "Pasta" });
        var foreignComponent = await CreateResourceAsync(other, "/api/mealcomponents", new { name = "Secret ingredient" });
        var foreignSide = await CreateResourceAsync(other, "/api/sidedishes", new { name = "Secret side" });

        Assert.Empty((await _client.GetFromJsonAsync<MealDto[]>("/api/mealcomponents"))!);
        Assert.Empty((await _client.GetFromJsonAsync<MealDto[]>("/api/sidedishes"))!);
        using var components = await _client.PutAsJsonAsync($"/api/meals/{meal}/components",
            new { componentIds = new[] { foreignComponent } });
        Assert.Equal(HttpStatusCode.BadRequest, components.StatusCode);

        using var plan = await _client.PostAsJsonAsync("/api/mealplans", new { year = 2026, calendarWeek = 40 });
        Assert.True(plan.IsSuccessStatusCode);
        using var add = await _client.PostAsJsonAsync("/api/mealplans/2026/40/entries",
            new { date = new DateOnly(2026, 9, 28), mealId = meal });
        Assert.True(add.IsSuccessStatusCode);
        using var sides = await _client.PutAsJsonAsync("/api/mealplans/2026/40/entries/2026-09-28/sidedishes",
            new { sideDishIds = new[] { foreignSide } });
        Assert.Equal(HttpStatusCode.BadRequest, sides.StatusCode);
    }

    [Fact]
    public async Task WeeklyPlans_SameWeekSeparate_AndForeignMealCannotBeUsed()
    {
        using var other = CreateClient();
        await SetupTwoFamiliesAsync(other);
        var firstMeal = await CreateResourceAsync(_client, "/api/meals", new { name = "First" });
        var secondMeal = await CreateResourceAsync(other, "/api/meals", new { name = "Second" });
        using var firstPlan = await _client.PostAsJsonAsync("/api/mealplans", new { year = 2026, calendarWeek = 40 });
        using var secondPlan = await other.PostAsJsonAsync("/api/mealplans", new { year = 2026, calendarWeek = 40 });
        Assert.True(firstPlan.IsSuccessStatusCode);
        Assert.True(secondPlan.IsSuccessStatusCode);
        using var invalid = await _client.PostAsJsonAsync("/api/mealplans/2026/40/entries",
            new { date = new DateOnly(2026, 9, 28), mealId = secondMeal });
        Assert.Equal(HttpStatusCode.NotFound, invalid.StatusCode);
        using var invalidBatch = await _client.PutAsJsonAsync("/api/mealplans/2026/40",
            new { entries = new[] { new { date = new DateOnly(2026, 9, 28), mealId = secondMeal } } });
        Assert.Equal(HttpStatusCode.BadRequest, invalidBatch.StatusCode);
        using var valid = await _client.PostAsJsonAsync("/api/mealplans/2026/40/entries",
            new { date = new DateOnly(2026, 9, 28), mealId = firstMeal });
        Assert.True(valid.IsSuccessStatusCode);
        using var read = await other.GetAsync("/api/mealplans/2026/40");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        using var json = JsonDocument.Parse(await read.Content.ReadAsStringAsync());
        Assert.Empty(json.RootElement.GetProperty("entries").EnumerateArray());
    }

    [Fact]
    public async Task ShoppingLists_SameWeekSeparate_AndForeignItemCannotBeChanged()
    {
        using var other = CreateClient();
        await SetupTwoFamiliesAsync(other);
        const string week = "/api/shoppinglists/2026/40";
        using var addFirst = await _client.PostAsJsonAsync(week + "/items", new { name = "Milk" });
        using var addSecond = await other.PostAsJsonAsync(week + "/items", new { name = "Bread" });
        Assert.Equal(HttpStatusCode.OK, addFirst.StatusCode);
        Assert.Equal(HttpStatusCode.OK, addSecond.StatusCode);
        var first = Assert.IsType<FamilyHub.Api.Controllers.ShoppingListResponse>(
            await addFirst.Content.ReadFromJsonAsync<FamilyHub.Api.Controllers.ShoppingListResponse>());
        var second = Assert.IsType<FamilyHub.Api.Controllers.ShoppingListResponse>(
            await addSecond.Content.ReadFromJsonAsync<FamilyHub.Api.Controllers.ShoppingListResponse>());
        Assert.NotEqual(first.Id, second.Id);
        var foreignItem = Assert.Single(second.Items).Id;
        using var change = await _client.PutAsJsonAsync(week + $"/items/{foreignItem}", new { isCompleted = true });
        using var delete = await _client.DeleteAsync(week + $"/items/{foreignItem}");
        Assert.Equal(HttpStatusCode.NotFound, change.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal("Milk", Assert.Single(first.Items).Name);
        using var get = await other.GetAsync(week);
        var remaining = Assert.IsType<FamilyHub.Api.Controllers.ShoppingListResponse>(
            await get.Content.ReadFromJsonAsync<FamilyHub.Api.Controllers.ShoppingListResponse>());
        Assert.Equal("Bread", Assert.Single(remaining.Items).Name);
    }

    [Fact]
    public async Task ApiDbContext_DeniesReadsAndWritesWithoutFamilyScope()
    {
        await SignInAsync(_client, "owner@example.test");
        var family = await CreateFamilyAsync(_client, "Test");
        Select(_client, family.Id);
        await CreateResourceAsync(_client, "/api/meals", new { name = "Scoped" });

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        Assert.Empty(await db.Meals.ToListAsync());
        db.Meals.Add(new FamilyHub.Domain.Meals.Meal("Unscoped"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private async Task SetupTwoFamiliesAsync(HttpClient other)
    {
        await SignInAsync(_client, "owner@example.test");
        await SignInAsync(other, "other@example.test");
        Select(_client, (await CreateFamilyAsync(_client, "First")).Id);
        Select(other, (await CreateFamilyAsync(other, "Second")).Id);
    }

    private static void Select(HttpClient client, Guid familyId)
    {
        client.DefaultRequestHeaders.Remove("X-Family-Id");
        client.DefaultRequestHeaders.Add("X-Family-Id", familyId.ToString("D"));
    }

    private static async Task<Guid> CreateResourceAsync(HttpClient client, string path, object payload)
    {
        using var response = await client.PostAsJsonAsync(path, payload);
        Assert.True(response.IsSuccessStatusCode, $"Unexpected HTTP {(int)response.StatusCode} for {path}");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private sealed record MealDto(Guid Id, string Name);

    private HttpClient CreateClient(string address = "https://localhost") =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(address),
            AllowAutoRedirect = false,
            HandleCookies = false
        });

    private async Task SignInAsync(HttpClient client, string email)
    {
        using var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, registration.StatusCode);
        using var confirmation = await client.GetAsync(_factory.Emails.ConfirmationLink(email));
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login?useCookies=false", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var tokens = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var access = tokens.RootElement.GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(access));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access);
    }

    private static async Task<FamilySummary> CreateFamilyAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync("/api/families", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Assert.IsType<FamilySummary>(await response.Content.ReadFromJsonAsync<FamilySummary>());
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
