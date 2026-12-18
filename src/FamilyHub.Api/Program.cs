using FamilyHub.Application.Shopping;
using FamilyHub.Infrastructure.Data;
using FamilyHub.Infrastructure.Identity;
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

builder.Services.AddFamilyHubIdentity();

builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

// Expose the entry point for WebApplicationFactory tests.
public partial class Program { }


