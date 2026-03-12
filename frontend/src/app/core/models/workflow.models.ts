export interface BaseDto {
  id: string;
  createdAt: string;
  updatedAt?: string;
  createdBy?: string;
}

export interface TenderDto extends BaseDto {
  projectName: string;
  budget: number;
  tenderDeadline: string;
  status: string;
  description?: string;
  industry: string;
  countryCode: string;
  client?: string;
  documentCount: number;
  proposedBidPrice?: number;
  bidRecommendation?: string;
}

export interface PaginatedResponse<T> {
  data: T[];
  total: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
}

export interface DashboardSummaryDto {
  totalTenders: number;
  activeTenders: number;
  plannedBids: number;
  averageWinProbability: number;
  totalBidValue: number;
  recentTenders: TenderProgressDto[];
}

export interface TenderProgressDto {
  tenderId: string;
  projectName: string;
  completionPercentage: number;
  currentStage: string;
  tenderDeadline: string;
  daysRemaining: number;
  bidRecommendation?: string;
}

export interface TenderAnalysisDto extends BaseDto {
  tenderId: string;
  scopeSummary?: string;
  detailedSummary?: string;
  summaryGeneratedAt?: string;
  estimatedValue?: number;
  fitScore: number;
  fitAssessment?: string;
  deadlineExtractionStatus?: string;
  extractedTenderDeadline?: string;
  extractedDeadlineConfidence?: number;
  extractionQualityScore?: number;
  extractionQualityBand?: string;
  categorySummaries?: TenderCategorySummaryDto[];
  completedAt?: string;
}

export interface TenderCategorySummaryDto {
  categoryKey: string;
  categoryTitle: string;
  summary: string;
  confidence?: number;
  isMandatoryCategory: boolean;
}

export interface FullAnalysisRunResponse {
  tenderId: string;
  documentsParsed: boolean;
  tenderAnalyzed: boolean;
  complianceAssessed: boolean;
  riskAssessed: boolean;
  costEstimated: boolean;
  decisionGenerated: boolean;
  feasibilityAssessed: boolean;
  intelligenceRefreshed: boolean;
  complianceScore?: number;
  riskScore?: number;
  proposedBidPrice?: number;
  recommendation?: string;
  feasibilityScore?: number;
  similarTenderCount: number;
}

export interface ComplianceAssessmentDto extends BaseDto {
  tenderId: string;
  complianceScore: number;
  isCompliant: boolean;
  status: string;
  deviationCount: number;
  deviations?: DeviationDto[];
}

export interface DeviationDto {
  id: string;
  ruleId: string;
  description: string;
  severity: string;
  costImpact: number;
  mitigationPath?: string;
}

export interface RiskAssessmentDto extends BaseDto {
  tenderId: string;
  overallRiskScore: number;
  riskLevel: string;
  identifiedRiskCount: number;
  status: string;
  riskFactors?: RiskFactorDto[];
}

export interface RiskFactorDto {
  id: string;
  riskType: string;
  description: string;
  likelihoodScore: number;
  impactScore: number;
  riskScore: number;
}

export interface CostSheetDto extends BaseDto {
  tenderId: string;
  projectCost: number;
  proposedBidPrice: number;
  proposedMargin: number;
  marginPercentage: number;
  status: string;
  pricingStrategy?: string;
  breakdowns?: CostBreakdownDto[];
}

export interface CostBreakdownDto {
  id: string;
  category: string;
  description: string;
  amount: number;
  quantity: number;
  unitPrice: number;
}

export interface BidDecisionDto extends BaseDto {
  tenderId: string;
  recommendation: string;
  overallScore: number;
  winProbability: number;
  justification?: string;
  status: string;
  scoringFactors?: ScoringFactorDto[];
}

export interface ScoringFactorDto {
  factor: string;
  score: number;
  weight: number;
  notes?: string;
}

export interface AssessComplianceRequest {
  tenderId: string;
  ruleSet?: string;
}

export interface AssessRiskRequest {
  tenderId: string;
}

export interface EstimateCostRequest {
  tenderId: string;
  pricingStrategy?: string;
  marginPercentage?: number;
}

export interface MakeBidDecisionRequest {
  tenderId: string;
  recommendation: string;
  justification?: string;
}

export interface CreateTenderRequest {
  projectName: string;
  budget: number;
  tenderDeadline?: string;
  description?: string;
  industry: string;
  countryCode: string;
  client?: string;
}

export interface TimelineMilestoneDto extends BaseDto {
  tenderId: string;
  milestone: string;
  scheduledDate: string;
  actualDate?: string;
  status: string;
  daysToDeadline: number;
}

export interface SimilarTenderDto {
  currentTenderId: string;
  historicalTenderId: string;
  historicalProjectName: string;
  similarityScore: number;
  historicalOutcome?: string;
  historicalBidPrice?: number;
  historicalWinProbability?: number;
}

export interface TenderIntelligenceDto {
  tenderId: string;
  similarTenderCount: number;
  averageSimilarityScore: number;
  averageHistoricalBidPrice?: number;
  averageHistoricalWinProbability?: number;
  similarTenders: SimilarTenderDto[];
}

export interface LotamWinnerDto {
  companyName: string;
  wonTenderCount: number;
  primaryIndustry: string;
}

export interface LotamCompanyEligibilityDto {
  companyName: string;
  isEligible: boolean;
  matchScore: number;
  matchedRequirements: string[];
  missingRequirements: string[];
  reasons: string[];
}

export interface LotamExtractionSummaryDto {
  clauseCount: number;
  sourceTypes: string[];
  tableRowCount: number;
  ocrHookTriggered: boolean;
  usedFallback: boolean;
  extractionQualityScore: number;
  extractionQualityBand: string;
}

export interface LotamComparisonResultDto {
  tenderId: string;
  countryCode: string;
  lotamApplied: boolean;
  isEligible: boolean;
  eligibilitySummary: string;
  requirementMatchScore: number;
  confidenceScore: number;
  keyFactors: string[];
  ineligibilityReasons: string[];
  evaluatedCompanyCount: number;
  eligibleCompanyCount: number;
  companyEvaluations: LotamCompanyEligibilityDto[];
  eligibleCompanies: LotamCompanyEligibilityDto[];
  topWinningCompanies: LotamWinnerDto[];
  tenderDocumentExtraction: LotamExtractionSummaryDto;
  lotamDocumentExtraction: LotamExtractionSummaryDto;
  fallbackFlowMessage?: string;
}

export interface StandardReferenceDto {
  code: string;
  title: string;
  category: string;
  domain: string;
  description: string;
  region?: string;
  version: string;
  isMandatory: boolean;
}

export interface FeasibilityAssessmentDto {
  tenderId: string;
  technicalFeasibilityScore: number;
  commercialFeasibilityScore: number;
  deliveryFeasibilityScore: number;
  overallFeasibilityScore: number;
  isFeasible: boolean;
  recommendation: string;
  keyConstraints: string[];
  keyStrengths: string[];
}

export interface AuditLogDto extends BaseDto {
  eventType: string;
  userId?: string;
  entityType?: string;
  entityId?: string;
  details?: string;
  impactedEntity?: string;
}

export interface TenderStageUpdate {
  tenderId: string;
  stage: string;
  status: string;
  message: string;
  progress: number;
  timestamp: string;
}

export interface DocumentDto extends BaseDto {
  tenderId: string;
  fileName: string;
  status: string;
  fileSizeBytes: number;
  blobPath?: string;
  pageCount?: number;
  fileType?: string;
  extractedClauseCount?: number;
}

export interface ClauseExtractionResult {
  clauseText: string;
  type: string;
  pageNumber: number;
  importance: string;
  sourceType: string;
  notes?: string;
}

export interface TableRowExtractionResult {
  rowNumber: number;
  cells: string[];
  sourceType: string;
}

export interface ParsedDocumentResult {
  documentId: string;
  extractedText: string;
  clauseCount: number;
  clauses: ClauseExtractionResult[];
  sourceTypes: string[];
  tableRowCount: number;
  tableRows: TableRowExtractionResult[];
  ocrHookTriggered: boolean;
  usedFallback: boolean;
  estimatedPageCount?: number;
  parseChunkCount?: number;
  extractionQualityScore?: number;
  extractionQualityBand?: string;
}

export interface DocumentSummaryResponse {
  detailedSummary?: string;
  summaryGeneratedAt?: string;
}

export interface JobTriggerResponse {
  jobId: string;
  tenderId: string;
  status: string;
}
