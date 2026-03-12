namespace TABMS.API.Shared.Mapping;

using AutoMapper;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;

/// <summary>
/// AutoMapper profile for entity-to-DTO mappings.
/// Manages all entity transformation and DTO creation.
/// 
/// Convention: CreateMap<Entity, Dto>() for each domain entity
/// </summary>
public class MappingProfile : Profile
{
    public MappingProfile()
    {
        CreateMap<Tender, TenderDto>()
            .ForMember(dest => dest.Budget, opt => opt.MapFrom(src => src.EstimatedBudget ?? 0))
            .ForMember(dest => dest.DocumentCount, opt => opt.MapFrom(src => src.Documents.Count))
            .ForMember(dest => dest.ProposedBidPrice, opt => opt.MapFrom(src => src.CostSheets != null ? src.CostSheets.FirstOrDefault()!.ProposedBidPrice : (decimal?)null))
            .ForMember(dest => dest.BidRecommendation, opt => opt.MapFrom(src => src.BidDecisions != null ? src.BidDecisions.FirstOrDefault()!.Recommendation : null));

        CreateMap<CreateTenderRequest, Tender>()
            .ForMember(dest => dest.EstimatedBudget, opt => opt.MapFrom(src => src.Budget))
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => "New"));

        CreateMap<UpdateTenderRequest, Tender>()
            .ForMember(dest => dest.EstimatedBudget, opt => opt.MapFrom(src => src.Budget))
            .ForAllMembers(opts => opts.Condition((src, dest, srcMember) => srcMember != null));

        CreateMap<Document, DocumentDto>()
            .ForMember(dest => dest.ExtractedClauseCount, opt => opt.MapFrom(src => src.Clauses.Count));

        CreateMap<ComplianceAssessment, ComplianceAssessmentDto>()
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => src.CompletedAt.HasValue ? "Completed" : "Pending"))
            .ForMember(dest => dest.Deviations, opt => opt.MapFrom(src => src.Deviations ?? new List<Deviation>()));

        CreateMap<Deviation, DeviationDto>();

        CreateMap<CostSheet, CostSheetDto>()
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => src.CompletedAt.HasValue ? "Completed" : "Pending"))
            .ForMember(dest => dest.Breakdowns, opt => opt.MapFrom(src => src.Breakdowns ?? new List<CostBreakdown>()));

        CreateMap<CostBreakdown, CostBreakdownDto>()
            .ForMember(dest => dest.Description, opt => opt.MapFrom(src => src.Justification ?? src.Category))
            .ForMember(dest => dest.Quantity, opt => opt.MapFrom(src => 1))
            .ForMember(dest => dest.UnitPrice, opt => opt.MapFrom(src => src.Amount));

        CreateMap<RiskAssessment, RiskAssessmentDto>()
            .ForMember(dest => dest.OverallRiskScore, opt => opt.MapFrom(src => (decimal)src.OverallRiskScore))
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => src.CompletedAt.HasValue ? "Completed" : "Pending"))
            .ForMember(dest => dest.RiskFactors, opt => opt.MapFrom(src => src.RiskFactors ?? new List<RiskFactor>()));

        CreateMap<RiskFactor, RiskFactorDto>()
            .ForMember(dest => dest.RiskType, opt => opt.MapFrom(src => src.Category))
            .ForMember(dest => dest.LikelihoodScore, opt => opt.MapFrom(src => (decimal)src.ProbabilityScore))
            .ForMember(dest => dest.ImpactScore, opt => opt.MapFrom(src => (decimal)(src.ImpactScore / 10.0)))
            .ForMember(dest => dest.RiskScore, opt => opt.MapFrom(src => (decimal)src.ExposureScore))
            .ForMember(dest => dest.MitigationActions, opt => opt.Ignore());

        CreateMap<MitigationAction, MitigationActionDto>()
            .ForMember(dest => dest.Action, opt => opt.MapFrom(src => src.ActionDescription));

        CreateMap<BidDecision, BidDecisionDto>()
            .ForMember(dest => dest.OverallScore, opt => opt.MapFrom(src => (decimal)src.OverallScore))
            .ForMember(dest => dest.WinProbability, opt => opt.MapFrom(src => (decimal)src.WinProbability))
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => src.DecisionDate.HasValue ? "Completed" : "Pending"))
            .ForMember(dest => dest.ScoringFactors, opt => opt.MapFrom(src => src.ScoringFactors ?? new List<ScoringFactor>()));

        CreateMap<ScoringFactor, ScoringFactorDto>()
            .ForMember(dest => dest.Factor, opt => opt.MapFrom(src => src.FactorName))
            .ForMember(dest => dest.Score, opt => opt.MapFrom(src => (decimal)src.Score))
            .ForMember(dest => dest.Weight, opt => opt.MapFrom(src => (decimal)src.Weight));

        CreateMap<MakeBidDecisionRequest, BidDecision>();

        CreateMap<User, UserDto>()
            .ForMember(dest => dest.Roles, opt => opt.MapFrom(src => src.UserRoles.Select(ur => ur.Role != null ? ur.Role.Name : string.Empty).Where(r => !string.IsNullOrWhiteSpace(r)).ToList()));

        CreateMap<Tender, TenderProgressDto>()
            .ForMember(dest => dest.TenderId, opt => opt.MapFrom(src => src.Id))
            .ForMember(dest => dest.DaysRemaining, opt => opt.MapFrom(src => (src.TenderDeadline - DateTime.UtcNow).Days))
            .ForMember(dest => dest.CompletionPercentage, opt => opt.MapFrom(src => CalculateCompletionPercentage(src)))
            .ForMember(dest => dest.CurrentStage, opt => opt.MapFrom(src => GetCurrentStage(src)))
            .ForMember(dest => dest.BidRecommendation, opt => opt.MapFrom(src => src.BidDecisions != null && src.BidDecisions.Any() ? src.BidDecisions.FirstOrDefault()!.Recommendation : null));
    }

    /// <summary>
    /// Helper to calculate tender completion percentage based on analysis stages.
    /// </summary>
    private static int CalculateCompletionPercentage(Tender tender)
    {
        int completion = 0;
        if (tender.Documents.Any(d => d.Status == "Parsed")) completion += 25;
        if (tender.ComplianceAssessments != null && tender.ComplianceAssessments.Any()) completion += 25;
        if (tender.CostSheets != null && tender.CostSheets.Any(cs => cs.CompletedAt.HasValue)) completion += 25;
        if (tender.RiskAssessments != null && tender.RiskAssessments.Any()) completion += 15;
        if (tender.BidDecisions != null && tender.BidDecisions.Any()) completion += 10;
        return Math.Min(completion, 100);
    }

    /// <summary>
    /// Helper to determine current analysis stage.
    /// </summary>
    private static string GetCurrentStage(Tender tender)
    {
        if (!tender.Documents.Any(d => d.Status == "Parsed")) return "Document Parsing";
        if (tender.ComplianceAssessments == null || !tender.ComplianceAssessments.Any()) return "Compliance";
        if (tender.CostSheets == null || !tender.CostSheets.Any(cs => cs.CompletedAt.HasValue)) return "Cost Estimation";
        if (tender.RiskAssessments == null || !tender.RiskAssessments.Any()) return "Risk Assessment";
        if (tender.BidDecisions == null || !tender.BidDecisions.Any()) return "Decision";
        return "Complete";
    }
}
