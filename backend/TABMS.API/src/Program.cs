using Azure.AI.OpenAI;
using FluentValidation;
using Hangfire;
using Hangfire.SqlServer;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using StackExchange.Redis;
using System.Text;
using TABMS.API.AI.AIOrchestration;
using TABMS.API.AI.BackgroundJobs;
using TABMS.API.AI.FeatureFlags;
using TABMS.API.AI.Observability;
using TABMS.API.AI.RuleEngine;
using TABMS.API.AI.SignalR;
using TABMS.API.DomainEvents;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Infrastructure.Persistence.Repositories;
using TABMS.API.Modules.Auth;
using TABMS.API.Modules.Audit.Services;
using TABMS.API.Modules.ComplianceEngine.Services;
using TABMS.API.Modules.CostEstimation.Services;
using TABMS.API.Modules.DecisionEngine.Services;
using TABMS.API.Modules.DashboardAnalytics.Services;
using TABMS.API.Modules.DocumentIntelligence.Services;
using TABMS.API.Modules.RiskEngine.Services;
using TABMS.API.Modules.TenderAnalysis.Services;
using TABMS.API.Modules.Intelligence.Services;
using TABMS.API.Modules.FeasibilityTracker.Services;
using TABMS.API.Modules.StandardsLibrary.Services;
using TABMS.API.Modules.Timeline.Services;
using TABMS.API.Shared.Exceptions;
using TABMS.API.Shared.Extensions;
using TABMS.API.Shared.Models;

// TABMS - Tender Analysis & Bid Management System (Modular Monolith, Phase 1)
// Entry point for .NET 8 API

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 1024L * 1024L * 1024L; // 1 GB
});

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 1024L * 1024L * 1024L; // 1 GB
});

#region Logging Setup (Serilog)
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/tabms-.txt", rollingInterval: RollingInterval.Day)
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "TABMS.API")
    .CreateLogger();

builder.Host.UseSerilog();
#endregion

#region Configuration
var keyVaultEndpoint = builder.Configuration["KeyVault:Endpoint"];
if (!string.IsNullOrEmpty(keyVaultEndpoint))
{
    // TODO: Add Azure Key Vault configuration in Phase 1
    // builder.Configuration.AddAzureKeyVault(...);
}
#endregion

#region Database Setup (EF Core + SQL Server)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<TabmsDbContext>(options =>
    options.UseSqlServer(connectionString, sqlOptions =>
        sqlOptions.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null)
    )
);

// Register repositories
builder.Services.AddScoped<IRepository<Tender>, TenantRepository<Tender>>();
builder.Services.AddScoped<IRepository<Document>, TenantRepository<Document>>();
builder.Services.AddScoped<IRepository<Clause>, TenantRepository<Clause>>();
builder.Services.AddScoped<IRepository<TenderAnalysis>, TenantRepository<TenderAnalysis>>();
builder.Services.AddScoped<IRepository<PromptVersion>, TenantRepository<PromptVersion>>();
builder.Services.AddScoped<IRepository<AIDecisionLog>, TenantRepository<AIDecisionLog>>();
builder.Services.AddScoped<IRepository<AuditLog>, TenantRepository<AuditLog>>();
#endregion

#region Caching Setup (Redis)
var redisConnection = builder.Configuration.GetConnectionString("Redis");
if (!string.IsNullOrEmpty(redisConnection))
{
    try
    {
        var redis = ConnectionMultiplexer.Connect(redisConnection);
        builder.Services.AddSingleton(redis);
        builder.Services.AddStackExchangeRedisCache(options =>
            options.ConfigurationOptions = ConfigurationOptions.Parse(redisConnection)
        );
        Log.Information("Redis cache configured successfully");
    }
    catch (Exception ex)
    {
        Log.Warning(ex, "Failed to connect to Redis. Caching will be disabled.");
    }
}
#endregion

#region Authentication (JWT + Multi-Tenant RBAC)
var jwtSettings = builder.Configuration.GetSection("Jwt");
var secretKey = jwtSettings["SecretKey"] ?? throw new InvalidOperationException("JWT SecretKey not configured");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
            ValidateIssuer = true,
            ValidIssuer = jwtSettings["Issuer"],
            ValidateAudience = true,
            ValidAudience = jwtSettings["Audience"],
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                Log.Warning("Authentication failed: {Message}", context.Exception?.Message);
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();
#endregion

#region OpenAI Setup (AI Orchestration)
var openAiApiKey = builder.Configuration["OpenAI:ApiKey"];
var openAiEndpoint = builder.Configuration["OpenAI:Endpoint"];
var openAiConfigured = !string.IsNullOrEmpty(openAiApiKey) && !string.IsNullOrEmpty(openAiEndpoint);

if (openAiConfigured)
{
    builder.Services.AddSingleton(new OpenAIClient(new Uri(openAiEndpoint), new Azure.AzureKeyCredential(openAiApiKey)));
    Log.Information("OpenAI client configured");
}
else
{
    Log.Warning("OpenAI configuration missing. AI orchestration will fail gracefully.");
}
#endregion

#region Hangfire Setup (Background Job Processing)
builder.Services.AddHangfire(config =>
    config
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseSqlServerStorage(connectionString)
);

builder.Services.AddHangfireServer(options =>
    options.WorkerCount = Environment.ProcessorCount
);
#endregion

#region SignalR Setup (Real-time Job Status)
builder.Services.AddSignalR();
#endregion

#region CORS Setup
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngularApp", policy =>
        policy
            .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? new[] { "http://localhost:4200" })
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials()
    );
});
#endregion

#region API Controllers & OpenAPI
builder.Services.AddControllers();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "TABMS API",
        Version = "v1",
        Description = "Tender Analysis & Bid Management System - Modular Monolith (Phase 1)"
    });
});
#endregion

#region Dependency Injection (Core Services & AI/ML)
// HTTP Context for tenant resolution
builder.Services.AddHttpContextAccessor();

// Domain Event Publisher (critical for async communication between modules)
builder.Services.AddDomainEventHandlers();

// AI Orchestration Services
builder.Services.AddScoped<AISecurityService>();
if (openAiConfigured)
{
    builder.Services.AddScoped<IAIOrchestrator, AIOrchestrationService>();
}
else
{
    builder.Services.AddScoped<IAIOrchestrator, NoOpAIOrchestrator>();
}
builder.Services.AddScoped<IRuleEngineService, RuleEngineService>();
builder.Services.AddScoped<IFeatureToggleService, FeatureToggleService>();
builder.Services.AddScoped<IObservabilityService, ObservabilityService>();
builder.Services.AddScoped<IDocumentParsingService, DocumentParsingService>();
builder.Services.AddScoped<ITenderAnalysisService, TenderAnalysisService>();    builder.Services.AddScoped<ITenderSummaryService, TenderSummaryService>();builder.Services.AddScoped<IAnalysisWorkflowService, AnalysisWorkflowService>();
builder.Services.AddScoped<ITenderSummaryPdfService, TenderSummaryPdfService>();
builder.Services.AddScoped<IComplianceAssessmentService, ComplianceAssessmentService>();
builder.Services.AddScoped<IRiskAssessmentService, RiskAssessmentService>();
builder.Services.AddScoped<ICostEstimationService, CostEstimationService>();
builder.Services.AddScoped<IBidDecisionService, BidDecisionService>();
builder.Services.AddScoped<IDashboardAnalyticsService, DashboardAnalyticsService>();
builder.Services.AddScoped<ITimelineService, TimelineService>();
builder.Services.AddScoped<IIntelligenceService, IntelligenceService>();
builder.Services.AddScoped<ILOTAMComparisonService, LOTAMComparisonService>();
builder.Services.AddScoped<IStandardsLibraryService, StandardsLibraryService>();
builder.Services.AddScoped<IFeasibilityTrackerService, FeasibilityTrackerService>();
builder.Services.AddScoped<IJobStatusNotifier, SignalRJobStatusNotifier>();
builder.Services.AddScoped<IAnalysisPipelineJobService, AnalysisPipelineJobService>();
builder.Services.AddScoped<DocumentPipelineJob>();
builder.Services.AddScoped<ComplianceAssessmentJob>();
builder.Services.AddScoped<RiskAssessmentJob>();
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<ITenantAdminBootstrapService, TenantAdminBootstrapService>();
builder.Services.AddScoped<Microsoft.AspNetCore.Identity.IPasswordHasher<User>, Microsoft.AspNetCore.Identity.PasswordHasher<User>>();

// Additional module services continue to be added incrementally during Sprint 6-9.
#endregion

#region Feature Management (Feature Toggles)
builder.Services.AddFeatureManagement();
#endregion

#region Validation (FluentValidation)
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);
#endregion

#region AutoMapper
builder.Services.AddAutoMapper(AppDomain.CurrentDomain.GetAssemblies());
#endregion

#region MediatR (Command/Query Pattern)
builder.Services.AddMediatR(typeof(Program).Assembly);
#endregion

var app = builder.Build();

#region Middleware Pipeline
// Exception handling (before other middleware)
app.UseExceptionHandling();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("AllowAngularApp");
app.UseAuthentication();
app.UseAuthorization();

// Hangfire Dashboard (protected in production)
app.UseHangfireDashboard();

app.MapControllers();
app.MapHub<JobStatusHub>("/hubs/job-status");

// Health check endpoint
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }));
#endregion

#region Application Startup
try
{
    Log.Information("Starting TABMS API (Modular Monolith, Phase 1)");
    
    // Migrate database on startup
    using (var scope = app.Services.CreateScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<TabmsDbContext>();
        var bootstrapService = scope.ServiceProvider.GetRequiredService<ITenantAdminBootstrapService>();
        Log.Information("Attempting database migration...");
        dbContext.Database.Migrate();
        Log.Information("Database migration completed successfully");
        await bootstrapService.EnsureSeedDataAsync();
        Log.Information("Bootstrap seeding completed successfully");
    }
    
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
#endregion

/// <summary>
/// SignalR Hub for real-time job status updates.
/// </summary>
public class JobStatusHub : Microsoft.AspNetCore.SignalR.Hub
{
    private readonly ILogger<JobStatusHub> _logger;

    public JobStatusHub(ILogger<JobStatusHub> logger)
    {
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation("Client connected to JobStatusHub: {ConnectionId}", Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public async Task SendJobUpdate(string jobId, string status, string message)
    {
        _logger.LogDebug("Broadcasting job update. JobId: {JobId}, Status: {Status}", jobId, status);
        await Clients.All.SendAsync("JobUpdated", jobId, status, message);
    }

    public async Task SubscribeToTender(string tenderId)
    {
        _logger.LogInformation("Client subscribed to tender: {TenderId}", tenderId);
        await Groups.AddToGroupAsync(Context.ConnectionId, $"tender-{tenderId}");
    }
}
