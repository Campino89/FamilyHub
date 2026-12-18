using FamilyHub.Application.Shopping;
using FamilyHub.Infrastructure.Data;
using FamilyHub.Api.Families;
using FamilyHub.Application.Families;
using FamilyHub.Infrastructure.Families;
using FamilyHub.Infrastructure.Identity;
using FamilyHub.Api.Identity;
using Microsoft.AspNetCore.Identity;
using FamilyHub.Infrastructure.Shopping;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();

builder.Services.AddDbContext<FamilyHubDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IShoppingListRepository, ShoppingListRepository>();
builder.Services.AddScoped<IWeeklyMealPlanReader, WeeklyMealPlanReader>();
builder.Services.AddScoped<ShoppingListService>();
builder.Services.AddScoped<IFamilyRepository, FamilyRepository>();
builder.Services.AddScoped<FamilyService>();
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddScoped<IFamilyInvitationRepository, FamilyInvitationRepository>();
builder.Services.AddScoped<FamilyInvitationService>();
builder.Services.AddFamilyAccessAuthorization();

builder.Services.AddIdentityApiEndpoints<ApplicationUser>(
        FamilyHub.Infrastructure.Identity.IdentityServiceCollectionExtensions.ConfigureOptions)
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<FamilyHubDbContext>();

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<IEmailSender<ApplicationUser>, DevelopmentIdentityEmailSender>();
}

builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Development authentication endpoints accept HTTPS only.
// Reject plaintext auth requests before reading the credential payload.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api") && !context.Request.IsHttps)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync("HTTPS is required for authentication.");
        return;
    }

    await next();
});

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();


app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

// Never expose the development email sender or identity endpoints in Production.
if (app.Environment.IsDevelopment())
{
    app.MapGroup("/api/auth").MapIdentityApi<ApplicationUser>();
    app.MapFamilyEndpoints();
}

app.Run();

// Expose the entry point for WebApplicationFactory tests.
public partial class Program { }
