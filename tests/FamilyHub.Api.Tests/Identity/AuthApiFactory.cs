using System.Collections.Concurrent;
using System.Net;
using FamilyHub.Infrastructure.Data;
using FamilyHub.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FamilyHub.Api.Tests.Identity;

internal sealed class AuthApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    public CapturingEmailSender Emails { get; } = new();

    private readonly string _environment;

    public AuthApiFactory(string environment = "Development")
    {
        _environment = environment;
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<FamilyHubDbContext>();
            services.RemoveAll<DbContextOptions<FamilyHubDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<IDbContextOptionsConfiguration<FamilyHubDbContext>>();
            services.AddDbContext<FamilyHubDbContext>(options => options.UseSqlite(_connection));

            services.RemoveAll<IEmailSender<ApplicationUser>>();
            services.AddSingleton<IEmailSender<ApplicationUser>>(Emails);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }

    public sealed class CapturingEmailSender : IEmailSender<ApplicationUser>
    {
        private readonly ConcurrentDictionary<string, string> _links = new(StringComparer.OrdinalIgnoreCase);

        public string ConfirmationLink(string email) => _links[email];

        public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink)
        {
            _links[email] = WebUtility.HtmlDecode(confirmationLink);
            return Task.CompletedTask;
        }

        public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
            Task.CompletedTask;

        public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
            Task.CompletedTask;
    }
}
