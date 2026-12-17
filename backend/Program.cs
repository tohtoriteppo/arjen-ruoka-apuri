using ArjenRuokaApuri.Api.Data;
using ArjenRuokaApuri.Api.Endpoints;
using ArjenRuokaApuri.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var env = sp.GetRequiredService<IHostEnvironment>();
    var connectionString = configuration.GetConnectionString("DefaultConnection")
        ?? "Data Source=Data/ruokaapuri.db";

    EnsureSqliteDirectoryExists(connectionString, env.ContentRootPath);
    options.UseSqlite(connectionString);
});

builder.Services.AddScoped<IHealthService, HealthService>();
builder.Services.AddScoped<IRecipeSearchService, RecipeSearchService>();
builder.Services.AddScoped<ISavedMealService, SavedMealService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    DatabaseInitializer.Initialize(db);
}

app.MapHealthEndpoints();
app.MapRecipeEndpoints();
app.MapSavedMealEndpoints();

app.Run();

static void EnsureSqliteDirectoryExists(string connectionString, string contentRootPath)
{
    var csb = new SqliteConnectionStringBuilder(connectionString);
    if (string.IsNullOrWhiteSpace(csb.DataSource) || csb.DataSource == ":memory:")
    {
        return;
    }

    var dbPath = Path.IsPathRooted(csb.DataSource)
        ? csb.DataSource
        : Path.Combine(contentRootPath, csb.DataSource);

    var directory = Path.GetDirectoryName(dbPath);
    if (!string.IsNullOrWhiteSpace(directory))
    {
        Directory.CreateDirectory(directory);
    }
}

public partial class Program;
