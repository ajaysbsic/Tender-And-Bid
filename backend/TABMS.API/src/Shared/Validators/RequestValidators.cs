namespace TABMS.API.Shared.Validators;

using FluentValidation;
using System.Linq.Expressions;
using TABMS.API.Shared.DTOs;

/// <summary>
/// Base validator with common rules for all validators.
/// </summary>
public abstract class BaseValidator<T> : AbstractValidator<T>
{
    protected void AddStandardEmailRules(Expression<Func<T, string>> selector)
    {
        RuleFor(selector)
            .NotEmpty().WithMessage("Email is required")
            .EmailAddress().WithMessage("Invalid email format");
    }

    protected void AddStandardPasswordRules(Expression<Func<T, string>> selector)
    {
        RuleFor(selector)
            .NotEmpty().WithMessage("Password is required")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters")
            .Matches(@"[A-Z]").WithMessage("Password must contain at least one uppercase letter")
            .Matches(@"[a-z]").WithMessage("Password must contain at least one lowercase letter")
            .Matches(@"[0-9]").WithMessage("Password must contain at least one digit")
            .Matches(@"[!@#$%^&*]").WithMessage("Password must contain at least one special character");
    }
}

#region Tender Validators

/// <summary>
/// Validator for CreateTenderRequest.
/// </summary>
public class CreateTenderRequestValidator : BaseValidator<CreateTenderRequest>
{
    public CreateTenderRequestValidator()
    {
        RuleFor(x => x.ProjectName)
            .NotEmpty().WithMessage("Project name is required")
            .Length(5, 255).WithMessage("Project name must be between 5 and 255 characters");

        RuleFor(x => x.Budget)
            .GreaterThan(0).WithMessage("Budget must be greater than 0")
            .LessThan(999999999).WithMessage("Budget is too large");

        RuleFor(x => x.TenderDeadline)
            .GreaterThan(DateTime.UtcNow).WithMessage("Tender deadline must be in the future")
            .LessThan(DateTime.UtcNow.AddYears(5)).WithMessage("Tender deadline must be within 5 years")
            .When(x => x.TenderDeadline.HasValue);

        RuleFor(x => x.Industry)
            .NotEmpty().WithMessage("Industry is required")
            .Must(x => IsValidIndustry(x)).WithMessage("Invalid industry selection");

        RuleFor(x => x.CountryCode)
            .NotEmpty().WithMessage("Country code is required")
            .Length(2).WithMessage("Country code must be exactly 2 characters")
            .Matches(@"^[A-Z]{2}$").WithMessage("Country code must be two uppercase letters (ISO-3166-1)");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description cannot exceed 500 characters");
    }

    private bool IsValidIndustry(string industry)
    {
        var validIndustries = new[] 
        { 
            "IT", "Healthcare", "Finance", "Manufacturing", "Energy", 
            "Telecom", "Retail", "Logistics", "Construction", "Government" 
        };
        return validIndustries.Contains(industry);
    }
}

/// <summary>
/// Validator for UpdateTenderRequest.
/// </summary>
public class UpdateTenderRequestValidator : BaseValidator<UpdateTenderRequest>
{
    public UpdateTenderRequestValidator()
    {
        RuleFor(x => x.ProjectName)
            .Length(5, 255).WithMessage("Project name must be between 5 and 255 characters")
            .When(x => !string.IsNullOrEmpty(x.ProjectName));

        RuleFor(x => x.Budget)
            .GreaterThan(0).WithMessage("Budget must be greater than 0")
            .When(x => x.Budget.HasValue);

        RuleFor(x => x.TenderDeadline)
            .GreaterThan(DateTime.UtcNow).WithMessage("Tender deadline must be in the future")
            .When(x => x.TenderDeadline.HasValue);

        RuleFor(x => x.Status)
            .Must(x => IsValidStatus(x)).WithMessage("Invalid tender status")
            .When(x => !string.IsNullOrEmpty(x.Status));
    }

    private bool IsValidStatus(string status)
    {
        var validStatuses = new[] { "Draft", "Submitted", "Under Review", "Won", "Lost", "Cancelled" };
        return validStatuses.Contains(status);
    }
}

#endregion

#region Cost Validators

public class AssessComplianceRequestValidator : BaseValidator<AssessComplianceRequest>
{
    public AssessComplianceRequestValidator()
    {
        RuleFor(x => x.TenderId)
            .NotEmpty().WithMessage("TenderId is required");

        RuleFor(x => x.RuleSet)
            .MaximumLength(100).WithMessage("RuleSet cannot exceed 100 characters")
            .When(x => !string.IsNullOrWhiteSpace(x.RuleSet));
    }
}

public class AssessRiskRequestValidator : BaseValidator<AssessRiskRequest>
{
    public AssessRiskRequestValidator()
    {
        RuleFor(x => x.TenderId)
            .NotEmpty().WithMessage("TenderId is required");
    }
}

/// <summary>
/// Validator for EstimateCostRequest.
/// </summary>
public class EstimateCostRequestValidator : BaseValidator<EstimateCostRequest>
{
    public EstimateCostRequestValidator()
    {
        RuleFor(x => x.TenderId)
            .NotEmpty().WithMessage("Tender ID is required");

        RuleFor(x => x.MarginPercentage)
            .InclusiveBetween(0, 100).WithMessage("Margin percentage must be between 0 and 100")
            .When(x => x.MarginPercentage.HasValue);

        RuleFor(x => x.PricingStrategy)
            .Must(x => IsValidPricingStrategy(x)).WithMessage("Invalid pricing strategy")
            .When(x => !string.IsNullOrEmpty(x.PricingStrategy));
    }

    private bool IsValidPricingStrategy(string strategy)
    {
        var validStrategies = new[] { "Standard", "Aggressive", "Premium", "Cost-Plus" };
        return validStrategies.Contains(strategy);
    }
}

#endregion

#region Decision Validators

/// <summary>
/// Validator for MakeBidDecisionRequest.
/// </summary>
public class MakeBidDecisionRequestValidator : BaseValidator<MakeBidDecisionRequest>
{
    public MakeBidDecisionRequestValidator()
    {
        RuleFor(x => x.TenderId)
            .NotEmpty().WithMessage("Tender ID is required");

        RuleFor(x => x.Recommendation)
            .NotEmpty().WithMessage("Recommendation is required")
            .Must(x => IsValidRecommendation(x)).WithMessage("Recommendation must be 'Bid', 'No Bid', or 'Hold'");

        RuleFor(x => x.Justification)
            .MaximumLength(1000).WithMessage("Justification cannot exceed 1000 characters")
            .Must(x => string.IsNullOrEmpty(x) || x.Length >= 10)
            .WithMessage("Justification must be at least 10 characters if provided");
    }

    private bool IsValidRecommendation(string recommendation)
    {
        var validRecommendations = new[] { "Bid", "No Bid", "Hold" };
        return validRecommendations.Contains(recommendation);
    }
}

#endregion

#region Authentication Validators

/// <summary>
/// Validator for LoginRequest.
/// </summary>
public class LoginRequestValidator : BaseValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        AddStandardEmailRules(x => x.Email);

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters");

        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("TenantId is required");
    }
}

/// <summary>
/// Validator for RegisterRequest.
/// </summary>
public class RegisterRequestValidator : BaseValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        AddStandardEmailRules(x => x.Email);
        AddStandardPasswordRules(x => x.Password);

        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("First name is required")
            .MaximumLength(100).WithMessage("First name cannot exceed 100 characters");

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("Last name is required")
            .MaximumLength(100).WithMessage("Last name cannot exceed 100 characters");

        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("TenantId is required");

        RuleFor(x => x.RoleName)
            .NotEmpty().WithMessage("RoleName is required")
            .MaximumLength(100).WithMessage("RoleName cannot exceed 100 characters");
    }
}

/// <summary>
/// Validator for RefreshTokenRequest.
/// </summary>
public class RefreshTokenRequestValidator : BaseValidator<RefreshTokenRequest>
{
    public RefreshTokenRequestValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty().WithMessage("Refresh token is required");

        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("TenantId is required");
    }
}

public class LogoutRequestValidator : BaseValidator<LogoutRequest>
{
    public LogoutRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => x.RevokeAllSessions || !string.IsNullOrWhiteSpace(x.RefreshToken))
            .WithMessage("Either set RevokeAllSessions=true or provide RefreshToken");
    }
}

public class ForgotPasswordRequestValidator : BaseValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        AddStandardEmailRules(x => x.Email);
        AddStandardPasswordRules(x => x.NewPassword);

        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("TenantId is required")
            .MaximumLength(100).WithMessage("TenantId cannot exceed 100 characters");
    }
}

#endregion

#region Admin Validators

public class UpsertRuleRequestValidator : BaseValidator<UpsertRuleRequest>
{
    public UpsertRuleRequestValidator()
    {
        RuleFor(x => x.RuleId)
            .NotEmpty().WithMessage("RuleId is required")
            .MaximumLength(100).WithMessage("RuleId cannot exceed 100 characters");

        RuleFor(x => x.RuleSet)
            .NotEmpty().WithMessage("RuleSet is required")
            .MaximumLength(100).WithMessage("RuleSet cannot exceed 100 characters");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Description is required")
            .MaximumLength(500).WithMessage("Description cannot exceed 500 characters");

        RuleFor(x => x.RuleExpression)
            .NotEmpty().WithMessage("RuleExpression is required");

        RuleFor(x => x.Severity)
            .Must(v => new[] { "Critical", "High", "Medium", "Low" }.Contains(v))
            .WithMessage("Severity must be one of: Critical, High, Medium, Low");
    }
}

public class UpsertFeatureFlagRequestValidator : BaseValidator<UpsertFeatureFlagRequest>
{
    public UpsertFeatureFlagRequestValidator()
    {
        RuleFor(x => x.FeatureName)
            .NotEmpty().WithMessage("FeatureName is required")
            .MaximumLength(100).WithMessage("FeatureName cannot exceed 100 characters");

        RuleFor(x => x.Rollout)
            .Must(v => new[] { "All", "Percentage", "UserList", "Custom" }.Contains(v))
            .WithMessage("Rollout must be one of: All, Percentage, UserList, Custom");

        RuleFor(x => x.RolloutPercentage)
            .InclusiveBetween(0, 100).WithMessage("RolloutPercentage must be between 0 and 100");
    }
}

#endregion

#region Document Validators

/// <summary>
/// Validator for UploadDocumentRequest.
/// </summary>
public class UploadDocumentRequestValidator : BaseValidator<UploadDocumentRequest>
{
    private static readonly string[] AllowedExtensions = { ".pdf", ".docx", ".xlsx", ".doc", ".xls" };
    private const long MaxFileSizeBytes = 1024L * 1024L * 1024L; // 1 GB

    public UploadDocumentRequestValidator()
    {
        RuleFor(x => x.TenderId)
            .NotEmpty().WithMessage("Tender ID is required");

        RuleFor(x => x.File)
            .NotNull().WithMessage("File is required")
            .Must(ValidateFileExtension).WithMessage("File type not supported. Allowed: PDF, DOCX, XLSX, DOC, XLS")
            .Must(ValidateFileSize).WithMessage($"File size cannot exceed {MaxFileSizeBytes / (1024 * 1024)} MB");

        RuleFor(x => x.Notes)
            .MaximumLength(500).WithMessage("Notes cannot exceed 500 characters")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }

    private bool ValidateFileExtension(IFormFile file)
    {
        if (file == null) return false;
        var extension = Path.GetExtension(file.FileName).ToLower();
        return AllowedExtensions.Contains(extension);
    }

    private bool ValidateFileSize(IFormFile file)
    {
        if (file == null) return false;
        return file.Length <= MaxFileSizeBytes;
    }
}

#endregion

#region Timeline Validators

public class CreateTimelineMilestoneRequestValidator : BaseValidator<CreateTimelineMilestoneRequest>
{
    public CreateTimelineMilestoneRequestValidator()
    {
        RuleFor(x => x.TenderId)
            .NotEmpty().WithMessage("TenderId is required");

        RuleFor(x => x.Milestone)
            .NotEmpty().WithMessage("Milestone is required")
            .MaximumLength(255).WithMessage("Milestone cannot exceed 255 characters");

        RuleFor(x => x.ScheduledDate)
            .GreaterThan(DateTime.UtcNow.AddDays(-1)).WithMessage("Scheduled date cannot be in the past");
    }
}

public class UpdateTimelineMilestoneRequestValidator : BaseValidator<UpdateTimelineMilestoneRequest>
{
    public UpdateTimelineMilestoneRequestValidator()
    {
        RuleFor(x => x.Milestone)
            .MaximumLength(255).WithMessage("Milestone cannot exceed 255 characters")
            .When(x => !string.IsNullOrWhiteSpace(x.Milestone));

        RuleFor(x => x.Status)
            .Must(v => string.IsNullOrWhiteSpace(v) || new[] { "Pending", "Completed", "Skipped", "Overdue" }.Contains(v))
            .WithMessage("Status must be one of: Pending, Completed, Skipped, Overdue");

        RuleFor(x => x)
            .Must(x => x.Milestone != null || x.ScheduledDate.HasValue || x.ActualDate.HasValue || x.Status != null)
            .WithMessage("At least one field must be provided for update");
    }
}

#endregion

#region Standards Library Validators

public class StandardsSearchRequestValidator : BaseValidator<StandardsSearchRequest>
{
    public StandardsSearchRequestValidator()
    {
        RuleFor(x => x.Query)
            .MaximumLength(200).WithMessage("Query cannot exceed 200 characters")
            .When(x => !string.IsNullOrWhiteSpace(x.Query));

        RuleFor(x => x.Domain)
            .MaximumLength(100).WithMessage("Domain cannot exceed 100 characters")
            .When(x => !string.IsNullOrWhiteSpace(x.Domain));

        RuleFor(x => x.Category)
            .MaximumLength(100).WithMessage("Category cannot exceed 100 characters")
            .When(x => !string.IsNullOrWhiteSpace(x.Category));

        RuleFor(x => x.Region)
            .MaximumLength(100).WithMessage("Region cannot exceed 100 characters")
            .When(x => !string.IsNullOrWhiteSpace(x.Region));
    }
}

#endregion

#region Feasibility Validators

public class AssessFeasibilityRequestValidator : BaseValidator<AssessFeasibilityRequest>
{
    public AssessFeasibilityRequestValidator()
    {
        RuleFor(x => x.TenderId)
            .NotEmpty().WithMessage("TenderId is required");
    }
}

#endregion
