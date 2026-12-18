using FamilyHub.Web.Components;
using FamilyHub.Web.Services.Auth;
using FamilyHub.Web.Services.Families;
using FamilyHub.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();



builder.Services.AddScoped<ShoppingListApiClient>();

builder.Services.AddFamilyHubWebAuthentication(builder.Configuration);
builder.Services.AddScoped<FamilyApiClient>();
builder.Services.AddScoped<InvitationApiClient>();
builder.Services.AddSingleton<ActiveFamilySelectionStore>();
builder.Services.AddScoped<IFamilyDataClientFactory, FamilyDataClientFactory>();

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

app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        if (FamilyHub.Web.Services.Pwa.PrivatePageCachePolicy.ShouldPreventCaching(
            context.Request.Path, context.Response.ContentType))
        {
            context.Response.Headers.CacheControl = "no-store";
        }
        return Task.CompletedTask;
    });

    await next(context);
});
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorPages();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
