using Microsoft.EntityFrameworkCore;
using TABMS.API.Shared.Models;

namespace TABMS.API.Infrastructure.Persistence;

/// <summary>
/// TabmsDbContext - Central database context for modular monolith.
/// Configures all entity mapping, relationships, and multi-tenant isolation.
/// </summary>
public class TabmsDbContext : DbContext
{
    private readonly string _currentTenantId;
    private readonly ILogger<TabmsDbContext> _logger;

    public string CurrentTenantId => _currentTenantId;

    public TabmsDbContext(DbContextOptions<TabmsDbContext> options, IHttpContextAccessor httpContextAccessor, ILogger<TabmsDbContext> logger)
        : base(options)
    {
        _logger = logger;
        
        // Extract TenantId from JWT claim (optional for startup/migrations/anonymous endpoints)
        _currentTenantId = httpContextAccessor?.HttpContext?.User?.FindFirst("TenantId")?.Value ?? string.Empty;
    }

    // Core Domain Entities
    public DbSet<Tender> Tenders { get; set; }
    public DbSet<Document> Documents { get; set; }
    public DbSet<Clause> Clauses { get; set; }
    public DbSet<DocumentMetadata> DocumentMetadata { get; set; }
    
    public DbSet<TenderAnalysis> TenderAnalyses { get; set; }
    public DbSet<ComplianceAssessment> ComplianceAssessments { get; set; }
    public DbSet<Deviation> Deviations { get; set; }
    public DbSet<CostSheet> CostSheets { get; set; }
    public DbSet<CostBreakdown> CostBreakdowns { get; set; }
    public DbSet<RiskAssessment> RiskAssessments { get; set; }
    public DbSet<RiskFactor> RiskFactors { get; set; }
    public DbSet<MitigationAction> MitigationActions { get; set; }
    public DbSet<BidDecision> BidDecisions { get; set; }
    public DbSet<ScoringFactor> ScoringFactors { get; set; }
    public DbSet<TenderSimilarity> TenderSimilarities { get; set; }
    public DbSet<Timeline> Timelines { get; set; }

    // Authentication & Authorization
    public DbSet<User> Users { get; set; }
    public DbSet<Role> Roles { get; set; }
    public DbSet<Permission> Permissions { get; set; }
    public DbSet<UserRole> UserRoles { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }

    // AI/ML & Observability
    public DbSet<PromptTemplate> PromptTemplates { get; set; }
    public DbSet<PromptVersion> PromptVersions { get; set; }
    public DbSet<AIDecisionLog> AIDecisionLogs { get; set; }
    public DbSet<RuleDefinition> RuleDefinitions { get; set; }
    public DbSet<FeatureFlag> FeatureFlags { get; set; }

    // Audit & Logging
    public DbSet<AuditLog> AuditLogs { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ===== GLOBAL QUERY FILTERS (Row-Level Security) =====
        // All TenantEntity queries automatically filtered by TenantId
        ApplyTenantFilters(modelBuilder);

        // ===== ENTITY CONFIGURATIONS =====
        ConfigureTenderEntities(modelBuilder);
        ConfigureComplianceEntities(modelBuilder);
        ConfigureCostEntities(modelBuilder);
        ConfigureRiskEntities(modelBuilder);
        ConfigureDecisionEntities(modelBuilder);
        ConfigureAuthEntities(modelBuilder);
        ConfigureAIEntities(modelBuilder);
        ConfigureAuditEntities(modelBuilder);

        // ===== VALUE CONVERSIONS & CONCURRENCY =====
        // Configure concurrency for optimistic locking
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            // Add concurrency token to all entities
            entity.FindPrimaryKey()?.DeclaringEntityType.AddProperty("RowVersion", typeof(byte[]));
        }
    }

    private void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        // Query filter for all TenantEntity derived entities
        var tenantEntityType = typeof(TenantEntity);
        
        foreach (var entity in modelBuilder.Model.GetEntityTypes()
            .Where(e => e.ClrType.IsAssignableTo(tenantEntityType)))
        {
            // Create filter expression:
            // t => string.IsNullOrWhiteSpace(CurrentTenantId) || t.TenantId == CurrentTenantId
            var parameter = System.Linq.Expressions.Expression.Parameter(entity.ClrType, "t");
            var property = System.Linq.Expressions.Expression.Property(parameter, "TenantId");

            var contextInstance = System.Linq.Expressions.Expression.Constant(this);
            var currentTenant = System.Linq.Expressions.Expression.Property(contextInstance, nameof(CurrentTenantId));

            var isNullOrWhiteSpaceMethod = typeof(string).GetMethod(
                nameof(string.IsNullOrWhiteSpace),
                [typeof(string)])!;

            var tenantMissing = System.Linq.Expressions.Expression.Call(isNullOrWhiteSpaceMethod, currentTenant);
            var sameTenant = System.Linq.Expressions.Expression.Equal(property, currentTenant);
            var condition = System.Linq.Expressions.Expression.OrElse(tenantMissing, sameTenant);

            var lambda = System.Linq.Expressions.Expression.Lambda(condition, parameter);

            modelBuilder.Entity(entity.ClrType).HasQueryFilter(lambda);
        }

        _logger.LogInformation("Applied tenant filter for TenantId: {TenantId}", string.IsNullOrWhiteSpace(_currentTenantId) ? "<none>" : _currentTenantId);
    }

    private void ConfigureTenderEntities(ModelBuilder modelBuilder)
    {
        // Tender
        modelBuilder.Entity<Tender>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ProjectName).IsRequired().HasMaxLength(255);
            entity.Property(e => e.Status).HasMaxLength(50);
            entity.Property(e => e.CountryCode).HasMaxLength(10);
            entity.HasIndex(e => new { e.TenantId, e.Status });
            entity.HasIndex(e => new { e.TenantId, e.TenderDeadline });
        });

        // Document
        modelBuilder.Entity<Document>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TenderId).IsRequired();
            entity.Property(e => e.FileName).IsRequired().HasMaxLength(255);
            entity.Property(e => e.Status).HasMaxLength(50);
            entity.HasOne(e => e.Tender)
                .WithMany(t => t.Documents)
                .HasForeignKey(e => e.TenderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.TenderId });
        });

        // Clause
        modelBuilder.Entity<Clause>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DocumentId).IsRequired();
            entity.Property(e => e.ClauseText).IsRequired();
            entity.Property(e => e.Type).HasMaxLength(50);
            entity.HasOne(e => e.Document)
                .WithMany(d => d.Clauses)
                .HasForeignKey(e => e.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.DocumentId });
        });

        // DocumentMetadata
        modelBuilder.Entity<DocumentMetadata>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DocumentId).IsRequired();
            entity.Property(e => e.Key).IsRequired().HasMaxLength(100);
            entity.HasOne(e => e.Document)
                .WithMany(d => d.Metadata)
                .HasForeignKey(e => e.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.DocumentId });
        });

        // Timeline
        modelBuilder.Entity<Timeline>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TenderId).IsRequired();
            entity.Property(e => e.Milestone).IsRequired().HasMaxLength(255);
            entity.HasOne(e => e.Tender)
                .WithMany()
                .HasForeignKey(e => e.TenderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.TenderId, e.ScheduledDate });
        });
    }

    private void ConfigureComplianceEntities(ModelBuilder modelBuilder)
    {
        // ComplianceAssessment
        modelBuilder.Entity<ComplianceAssessment>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TenderId).IsRequired();
            entity.Property(e => e.RuleSet).HasMaxLength(100);
            entity.HasOne(e => e.Tender)
                .WithMany(t => t.ComplianceAssessments)
                .HasForeignKey(e => e.TenderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.TenderId });
        });

        // Deviation
        modelBuilder.Entity<Deviation>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ComplianceAssessmentId).IsRequired();
            entity.Property(e => e.RuleId).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Severity).HasMaxLength(50);
            entity.HasOne(e => e.Assessment)
                .WithMany(c => c.Deviations)
                .HasForeignKey(e => e.ComplianceAssessmentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.ComplianceAssessmentId });
        });
    }

    private void ConfigureCostEntities(ModelBuilder modelBuilder)
    {
        // CostSheet
        modelBuilder.Entity<CostSheet>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TenderId).IsRequired();
            entity.HasOne(e => e.Tender)
                .WithMany(t => t.CostSheets)
                .HasForeignKey(e => e.TenderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.TenderId });
        });

        // CostBreakdown
        modelBuilder.Entity<CostBreakdown>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.CostSheetId).IsRequired();
            entity.Property(e => e.Category).IsRequired().HasMaxLength(100);
            entity.HasOne(e => e.CostSheet)
                .WithMany(c => c.Breakdowns)
                .HasForeignKey(e => e.CostSheetId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.CostSheetId });
        });
    }

    private void ConfigureRiskEntities(ModelBuilder modelBuilder)
    {
        // RiskAssessment
        modelBuilder.Entity<RiskAssessment>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TenderId).IsRequired();
            entity.HasOne(e => e.Tender)
                .WithMany(t => t.RiskAssessments)
                .HasForeignKey(e => e.TenderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.TenderId });
        });

        // RiskFactor
        modelBuilder.Entity<RiskFactor>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RiskAssessmentId).IsRequired();
            entity.Property(e => e.Category).IsRequired().HasMaxLength(100);
            entity.HasOne(e => e.Assessment)
                .WithMany(r => r.RiskFactors)
                .HasForeignKey(e => e.RiskAssessmentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.RiskAssessmentId });
        });

        // MitigationAction
        modelBuilder.Entity<MitigationAction>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RiskAssessmentId).IsRequired();
            entity.HasOne(e => e.Assessment)
                .WithMany(r => r.MitigationActions)
                .HasForeignKey(e => e.RiskAssessmentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.RiskAssessmentId });
        });
    }

    private void ConfigureDecisionEntities(ModelBuilder modelBuilder)
    {
        // BidDecision
        modelBuilder.Entity<BidDecision>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TenderId).IsRequired();
            entity.HasOne(e => e.Tender)
                .WithMany(t => t.BidDecisions)
                .HasForeignKey(e => e.TenderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.TenderId });
        });

        // ScoringFactor
        modelBuilder.Entity<ScoringFactor>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.BidDecisionId).IsRequired();
            entity.HasOne(e => e.Decision)
                .WithMany(d => d.ScoringFactors)
                .HasForeignKey(e => e.BidDecisionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.BidDecisionId });
        });

        // TenderAnalysis
        modelBuilder.Entity<TenderAnalysis>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TenderId).IsRequired();
            entity.HasOne(e => e.Tender)
                .WithMany(t => t.Analyses)
                .HasForeignKey(e => e.TenderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.TenderId });
        });

        // TenderSimilarity
        modelBuilder.Entity<TenderSimilarity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.CurrentTenderId).IsRequired();
            entity.Property(e => e.HistoricalTenderId).IsRequired();
            entity.HasOne(e => e.CurrentTender)
                .WithMany()
                .HasForeignKey(e => e.CurrentTenderId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.HistoricalTender)
                .WithMany()
                .HasForeignKey(e => e.HistoricalTenderId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(e => new { e.TenantId, e.CurrentTenderId });
        });
    }

    private void ConfigureAuthEntities(ModelBuilder modelBuilder)
    {
        // User (NOT multi-tenant at user table level - handled at app level)
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Email).IsRequired().HasMaxLength(255);
            entity.HasIndex(e => e.Email).IsUnique();
            entity.Property(e => e.PasswordHash).IsRequired();
        });

        // Role
        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            entity.HasIndex(e => new { e.TenantId, e.Name }).IsUnique();
        });

        // Permission
        modelBuilder.Entity<Permission>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Resource).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Action).IsRequired().HasMaxLength(100);
            entity.HasOne(e => e.Role)
                .WithMany(r => r.Permissions)
                .HasForeignKey(e => e.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // UserRole
        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User)
                .WithMany(u => u.UserRoles)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Role)
                .WithMany()
                .HasForeignKey(e => e.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.UserId, e.TenantId }).IsUnique();
        });

        // RefreshToken
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Token).IsRequired().HasMaxLength(512);
            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.UserId, e.TenantId, e.IsRevoked });
            entity.HasIndex(e => e.Token).IsUnique();
        });
    }

    private void ConfigureAIEntities(ModelBuilder modelBuilder)
    {
        // PromptTemplate
        modelBuilder.Entity<PromptTemplate>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.UseCase).IsRequired().HasMaxLength(100);
            entity.HasIndex(e => new { e.TenantId, e.UseCase });
        });

        // PromptVersion
        modelBuilder.Entity<PromptVersion>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TemplateId).IsRequired();
            entity.HasOne(e => e.Template)
                .WithMany(t => t.Versions)
                .HasForeignKey(e => e.TemplateId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.TenantId, e.TemplateId, e.IsActive });
        });

        // AIDecisionLog
        modelBuilder.Entity<AIDecisionLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.UseCase).HasMaxLength(100);
            entity.HasIndex(e => new { e.TenantId, e.CreatedAt });
            entity.HasIndex(e => new { e.TenantId, e.UseCase });
        });

        // RuleDefinition
        modelBuilder.Entity<RuleDefinition>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RuleId).IsRequired().HasMaxLength(100);
            entity.HasIndex(e => new { e.TenantId, e.RuleId }).IsUnique();
        });

        // FeatureFlag
        modelBuilder.Entity<FeatureFlag>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.FeatureName).IsRequired().HasMaxLength(100);
            entity.HasIndex(e => new { e.TenantId, e.FeatureName }).IsUnique();
        });
    }

    private void ConfigureAuditEntities(ModelBuilder modelBuilder)
    {
        // AuditLog
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EventType).IsRequired().HasMaxLength(100);
            entity.HasIndex(e => new { e.TenantId, e.CreatedAt });
            entity.HasIndex(e => new { e.TenantId, e.EventType });
        });
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Apply soft delete filter
        var deleteEntries = ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Deleted && e.Entity is BaseEntity)
            .ToList();

        foreach (var entry in deleteEntries)
        {
            entry.State = EntityState.Modified;
            var entity = entry.Entity as BaseEntity;
            if (entity != null)
            {
                entity.IsDeleted = true;
                entity.DeletedAt = DateTime.UtcNow;
            }
        }

        // Update timestamps
        var modifiedEntries = ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified);

        foreach (var entry in modifiedEntries)
        {
            if (entry.Entity is BaseEntity entity)
            {
                if (entry.State == EntityState.Added)
                {
                    entity.CreatedAt = DateTime.UtcNow;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entity.UpdatedAt = DateTime.UtcNow;
                }
            }
        }

        return await base.SaveChangesAsync(cancellationToken);
    }
}
