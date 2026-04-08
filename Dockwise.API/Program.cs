using Dockwise.API.Data;
using Dockwise.API.Rules;
using Dockwise.API.Rules.Security;
using Dockwise.API.Rules.Performance;
using Dockwise.API.Rules.Size;
using Dockwise.API.Rules.Maintainability;
using Dockwise.API.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ── Controllers & API docs ──────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title       = "Dockwise API",
        Version     = "v1",
        Description = "Dockerfile static analysis that scores your Dockerfile across Security, " +
                      "Performance, Size, and Maintainability with line-level fix suggestions.",
    });
});

// ── Database ────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// ── CORS — allow Next.js dev server ────────────────────────────────────────
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy
            .WithOrigins(
                "https://dockwise-frontend-proyeteis-projects.vercel.app",   // Next.js dev
                "https://localhost:3000")
            .AllowAnyMethod()
            .AllowAnyHeader());
});

// ── Application services ────────────────────────────────────────────────────
builder.Services.AddScoped<IDockerfileParserService, DockerfileParserService>();
builder.Services.AddScoped<IAnalysisEngineService,  AnalysisEngineService>();
builder.Services.AddScoped<IAnalysisHistoryService, AnalysisHistoryService>();

// ── Rule engine — register every IRuleCheck implementation ─────────────────
// Adding a new rule = add one line here. The engine receives IEnumerable<IRuleCheck>
// and iterates all of them without knowing what's registered.
builder.Services.AddScoped<IRuleCheck, PinnedBaseImageRule>();
builder.Services.AddScoped<IRuleCheck, NoRootUserRule>();
builder.Services.AddScoped<IRuleCheck, SecretInEnvRule>();
builder.Services.AddScoped<IRuleCheck, NoAddInsteadOfCopyRule>();
builder.Services.AddScoped<IRuleCheck, LayerOrderingRule>();
builder.Services.AddScoped<IRuleCheck, CombineRunCommandsRule>();
builder.Services.AddScoped<IRuleCheck, MultiStageBuildOpportunityRule>();
builder.Services.AddScoped<IRuleCheck, UseAlpineBaseRule>();
builder.Services.AddScoped<IRuleCheck, CleanPackageCacheRule>();
builder.Services.AddScoped<IRuleCheck, CopySpecificFilesRule>();
builder.Services.AddScoped<IRuleCheck, HasHealthcheckRule>();
builder.Services.AddScoped<IRuleCheck, HasWorkdirRule>();
builder.Services.AddScoped<IRuleCheck, LabelMetadataRule>();
builder.Services.AddScoped<IRuleCheck, HasEntrypointOrCmdRule>();
builder.Services.AddScoped<IRuleCheck, DeprecatedMaintainerRule>();

// ── Build ───────────────────────────────────────────────────────────────────
var app = builder.Build();

// Auto-apply EF Core migrations on startup in ALL environments
using var scope = app.Services.CreateScope();
var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
db.Database.Migrate();


// Development only middleware
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("Frontend");
app.MapControllers();

// Simple health check endpoint
app.MapGet("/api/health", () => Results.Ok(new { status = "ok", timestamp = DateTime.UtcNow }));

app.Run();