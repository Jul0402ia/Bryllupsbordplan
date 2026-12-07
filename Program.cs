using Bryllupsbordplan.Application;
using Bryllupsbordplan.Components;
using Bryllupsbordplan.Infrastructure;
using Microsoft.AspNetCore.Localization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
var directory = builder.Configuration["Planner:DataDirectory"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "AppData");
Directory.CreateDirectory(directory);
// Keep the default context available for EF migration tooling.
builder.Services.AddDbContextFactory<PlannerDbContext>(options => options.UseSqlite(
    SqlitePlanCatalog.ConnectionString(Path.Combine(directory, "bordplan.db"), SqliteOpenMode.ReadWriteCreate)));
builder.Services.AddSingleton(services => new SqlitePlanCatalog(directory,
    services.GetRequiredService<ILogger<SqlitePlanCatalog>>()));
builder.Services.AddSingleton<IPlanCatalog>(services => services.GetRequiredService<SqlitePlanCatalog>());
builder.Services.AddScoped<IPlanStore, SqlitePlanStore>();
builder.Services.AddScoped<PlanService>();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();
app.UseRequestLocalization(new RequestLocalizationOptions().SetDefaultCulture("da-DK")
    .AddSupportedCultures("da-DK").AddSupportedUICultures("da-DK"));
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

await app.Services.GetRequiredService<SqlitePlanCatalog>().InitializeAsync();

await app.RunAsync();
