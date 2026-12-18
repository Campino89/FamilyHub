using FamilyHub.Web.Components;
using FamilyHub.Web.Services.Auth;
using FamilyHub.Web.Services.Families;
using FamilyHub.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddHttpClient("FamilyHubApi", client =>
{
    client.BaseAddress = new Uri(
        builder.Configuration["ApiBaseUrl"]!);
});

builder.Services.AddScoped<ShoppingListApiClient>();

builder.Services.AddFamilyHubWebAuthentication(builder.Configuration);
builder.Services.AddScoped<FamilyApiClient>();
builder.Services.AddScoped<InvitationApiClient>();
builder.Services.AddSingleton<ActiveFamilySelectionStore>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorPages();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
