using FamilyHub.Infrastructure.Data;
using FamilyHub.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FamilyHub.Infrastructure.Tests.Identity;

public sealed class IdentityPersistenceTests : IDisposable
{
    private const string Password = "a long test passphrase";
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _services;

    public IdentityPersistenceTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<FamilyHubDbContext>(options => options.UseSqlite(_connection));
        services.AddFamilyHubIdentity();
        _services = services.BuildServiceProvider();

        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        if (!db.Database.IsSqlite())
            throw new InvalidOperationException("Identity tests must use SQLite.");
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task CreateUser_PersistsGuidAndNormalizedEmail()
    {
        Guid id;
        using (var scope = _services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = NewUser("person@example.test");
            var result = await manager.CreateAsync(user, Password);
            Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(x => x.Description)));
            Assert.NotEqual(Guid.Empty, user.Id);
            id = user.Id;
        }
        using (var scope = _services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = Assert.IsType<ApplicationUser>(await manager.FindByEmailAsync("PERSON@example.test"));
            Assert.Equal(id, user.Id);
            Assert.Equal("PERSON@EXAMPLE.TEST", user.NormalizedEmail);
            Assert.False(user.EmailConfirmed);
        }
    }

    [Fact]
    public async Task CreateUser_StoresHashAndValidatesPassword()
    {
        using (var scope = _services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var result = await manager.CreateAsync(NewUser("hash@example.test"), Password);
            Assert.True(result.Succeeded);
        }
        using (var scope = _services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = Assert.IsType<ApplicationUser>(await manager.FindByEmailAsync("hash@example.test"));
            Assert.False(string.IsNullOrWhiteSpace(user.PasswordHash));
            Assert.NotEqual(Password, user.PasswordHash);
            Assert.True(await manager.CheckPasswordAsync(user, Password));
            Assert.False(await manager.CheckPasswordAsync(user, "incorrect password"));
        }
    }

    [Fact]
    public async Task CreateUser_RejectsShortPassword()
    {
        using var scope = _services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var result = await manager.CreateAsync(NewUser("short@example.test"), "Short12!");
        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, x => x.Code == "PasswordTooShort");
        Assert.Null(await manager.FindByEmailAsync("short@example.test"));
    }

    [Fact]
    public async Task CreateUser_RejectsDuplicateNormalizedEmail()
    {
        using var scope = _services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await manager.CreateAsync(NewUser("same@example.test"), Password)).Succeeded);
        var duplicate = NewUser("SAME@example.test");
        duplicate.UserName = "different-user";
        var result = await manager.CreateAsync(duplicate, Password);
        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, x => x.Code == "DuplicateEmail");
    }

    [Fact]
    public async Task RoleAssignment_PersistsAcrossScopes()
    {
        using (var scope = _services.CreateScope())
        {
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var role = new IdentityRole<Guid>("TestRole") { Id = Guid.NewGuid() };
            Assert.True((await roleManager.CreateAsync(role)).Succeeded);
            var user = NewUser("roles@example.test");
            Assert.True((await manager.CreateAsync(user, Password)).Succeeded);
            Assert.True((await manager.AddToRoleAsync(user, "TestRole")).Succeeded);
        }
        using (var scope = _services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = Assert.IsType<ApplicationUser>(await manager.FindByEmailAsync("roles@example.test"));
            Assert.True(await manager.IsInRoleAsync(user, "TestRole"));
        }
    }

    [Fact]
    public void IdentityOptions_ConfigureEmailConfirmationAndLockout()
    {
        using var scope = _services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<IdentityOptions>>().Value;
        Assert.True(options.User.RequireUniqueEmail);
        Assert.Equal(15, options.Password.RequiredLength);
        Assert.True(options.SignIn.RequireConfirmedEmail);
        Assert.True(options.Lockout.AllowedForNewUsers);
        Assert.Equal(5, options.Lockout.MaxFailedAccessAttempts);
        Assert.Equal(TimeSpan.FromMinutes(15), options.Lockout.DefaultLockoutTimeSpan);
    }

    private static ApplicationUser NewUser(string email) => new()
    {
        Email = email,
        UserName = email
    };

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }
}
