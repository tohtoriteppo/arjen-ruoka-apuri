using ArjenRuokaApuri.Api.Agent;
using ArjenRuokaApuri.Api.Agent.Skills;
using ArjenRuokaApuri.Api.Agent.Tools;
using ArjenRuokaApuri.Api.Data;
using ArjenRuokaApuri.Api.Endpoints;
using ArjenRuokaApuri.Api.Rag;
using ArjenRuokaApuri.Api.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

if (args.Length > 0 && args[0].Equals("rag", StringComparison.OrdinalIgnoreCase))
{
    var exitCode = await RagCliRunner.RunAsync(args[1..]);
    Environment.ExitCode = exitCode;
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var env = sp.GetRequiredService<IHostEnvironment>();
    var rawConnectionString = configuration.GetConnectionString("DefaultConnection")
        ?? "Data Source=Data/ruokaapuri.db";

    var resolvedConnectionString = ResolveSqliteConnectionString(rawConnectionString, env.ContentRootPath);
    options.UseSqlite(resolvedConnectionString);
});

builder.Services.AddScoped<IHealthService, HealthService>();
builder.Services.AddScoped<IRecipeSearchService, RecipeSearchService>();
builder.Services.AddScoped<ISavedMealService, SavedMealService>();
builder.Services.AddScoped<SearchRecipesTool>();
builder.Services.AddScoped<ListSavedMealsTool>();
builder.Services.AddScoped<SearchDocsTool>();
builder.Services.AddScoped<IAgentTool>(sp => sp.GetRequiredService<SearchRecipesTool>());
builder.Services.AddScoped<IAgentTool>(sp => sp.GetRequiredService<ListSavedMealsTool>());
builder.Services.AddScoped<IAgentTool>(sp => sp.GetRequiredService<SearchDocsTool>());
builder.Services.AddSingleton(new RagOptions());
builder.Services.AddScoped<IRagRetriever>(sp =>
{
    var env = sp.GetRequiredService<IHostEnvironment>();
    var options = sp.GetRequiredService<RagOptions>();
    var indexDir = Path.Combine(env.ContentRootPath, "Data", "rag-index");
    return new ConfiguredRagRetriever(indexDir, options);
});
builder.Services.AddScoped<IRagAnswerGenerator>(_ =>
{
    var generationModel = DotEnvLoader.ResolveValue("GEMINI_GENERATION_MODEL") ?? "gemini-3.5-flash-lite";
    return new GeminiRagAnswerGenerator(() => DotEnvLoader.ResolveValue("GEMINI_API_KEY"), generationModel);
});
builder.Services.AddScoped<IRagAnswerService, RagAnswerService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new PendingActionOptions());
builder.Services.AddSingleton<IExternalActionAdapter, InMemoryMockExternalActionAdapter>();
builder.Services.AddSingleton<IPendingActionTestHook, NoOpPendingActionTestHook>();
builder.Services.AddScoped<IPendingActionService, PendingActionService>();
builder.Services.AddSingleton(new OperatorQuotaOptions());
builder.Services.AddSingleton<IOperatorDailyQuota, InMemoryOperatorDailyQuota>();
builder.Services.AddSingleton(new AgentLoopOptions());
builder.Services.AddSingleton<IAgentSkillLoader>(sp =>
{
    var env = sp.GetRequiredService<IHostEnvironment>();
    return new AgentSkillLoader(Path.Combine(env.ContentRootPath, "Agent", "Skills"));
});
builder.Services.AddScoped<IAgentLlmClient, OfflineAgentLlmClient>();
builder.Services.AddScoped<IMealAssistantAgent, MealAssistantAgent>();

var app = builder.Build();

app.UseExceptionHandler(exceptionApp =>
{
    exceptionApp.Run(async context =>
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        if (feature?.Error is BadHttpRequestException)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new
            {
                error = "Virheellinen pyyntö. Tarkista lähetetyt tiedot."
            });
            return;
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new
        {
            error = "Palvelussa tapahtui odottamaton virhe."
        });
    });
});

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    DatabaseInitializer.Initialize(db);
}

app.MapHealthEndpoints();
app.MapRecipeEndpoints();
app.MapSavedMealEndpoints();
app.MapAgentEndpoints();
app.MapRagEndpoints();
app.MapPendingActionEndpoints();

app.Run();

static string ResolveSqliteConnectionString(string connectionString, string contentRootPath)
{
    var csb = new SqliteConnectionStringBuilder(connectionString);
    if (string.IsNullOrWhiteSpace(csb.DataSource) || csb.DataSource == ":memory:")
    {
        return connectionString;
    }

    var dbPath = Path.IsPathRooted(csb.DataSource)
        ? csb.DataSource
        : Path.Combine(contentRootPath, csb.DataSource);

    var directory = Path.GetDirectoryName(dbPath);
    if (!string.IsNullOrWhiteSpace(directory))
    {
        Directory.CreateDirectory(directory);
    }

    csb.DataSource = dbPath;
    return csb.ToString();
}

public partial class Program;
