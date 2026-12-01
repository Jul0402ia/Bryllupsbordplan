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
var database = new SqliteConnectionStringBuilder
{
    DataSource = Path.Combine(directory, "bordplan.db"),
    ForeignKeys = true,
    DefaultTimeout = 10
};

builder.Services.AddDbContextFactory<PlannerDbContext>(options => options.UseSqlite(database.ToString()));
builder.Services.AddScoped<IPlanStore, SqlitePlanStore>();
builder.Services.AddScoped<PlanService>();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();
app.UseRequestLocalization(new RequestLocalizationOptions().SetDefaultCulture("da-DK")
    .AddSupportedCultures("da-DK").AddSupportedUICultures("da-DK"));
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

await using (var scope = app.Services.CreateAsyncScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<PlannerDbContext>>();
    await using var context = await factory.CreateDbContextAsync();
    await context.Database.MigrateAsync();
}

await app.RunAsync();
