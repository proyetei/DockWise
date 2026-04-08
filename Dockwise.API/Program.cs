using System.Text;
using Microsoft.AspNetCore.HttpOverrides;
using Dockwise.API.Data;
using Dockwise.API.Rules;
using Dockwise.API.Rules.Security;
using Dockwise.API.Rules.Performance;
using Dockwise.API.Rules.Size;
using Dockwise.API.Rules.Maintainability;
using Dockwise.API.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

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

    // Allow sending JWT from Swagger UI
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name         = "Authorization",
        Type         = SecuritySchemeType.Http,
        Scheme       = "Bearer",
        BearerFormat = "JWT",
        In           = ParameterLocation.Header,
        Description  = "Enter your JWT token (without the 'Bearer ' prefix).",
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// ── Database ────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// ── JWT Authentication ───────────────────────────────────────────────────────
var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtSecret  = jwtSection["Secret"]
    ?? throw new InvalidOperationException("Jwt:Secret is not configured.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer           = true,
            ValidateAudience         = true,
            ValidateLifetime         = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer              = jwtSection["Issuer"],
            ValidAudience            = jwtSection["Audience"],
            IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ClockSkew                = TimeSpan.Zero,
        };
    });

builder.Services.AddAuthorization();

// ── CORS — allow Next.js dev server ────────────────────────────────────────
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy
            .WithOrigins(
                "https://dockwise-frontend.vercel.app",  // Next.js prod
                "http://localhost:3000",
                "https://localhost:3000")
            .AllowAnyMethod()
            .AllowAnyHeader());
});

// ── Application services ────────────────────────────────────────────────────
builder.Services.AddScoped<IDockerfileParserService, DockerfileParserService>();
builder.Services.AddScoped<IAnalysisEngineService,  AnalysisEngineService>();
builder.Services.AddScoped<IAnalysisHistoryService, AnalysisHistoryService>();
builder.Services.AddScoped<IAuthService,            AuthService>();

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

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedFor,
});
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Simple health check endpoint
app.MapGet("/api/health", () => Results.Ok(new { status = "ok", timestamp = DateTime.UtcNow }));

app.Run();
