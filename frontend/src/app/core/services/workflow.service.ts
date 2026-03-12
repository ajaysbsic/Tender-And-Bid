import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';

import {
  AssessComplianceRequest,
  AssessRiskRequest,
  AuditLogDto,
  BidDecisionDto,
  ComplianceAssessmentDto,
  CostSheetDto,
  CreateTenderRequest,
  DashboardSummaryDto,
  DocumentDto,
  DocumentSummaryResponse,
  EstimateCostRequest,
  FeasibilityAssessmentDto,
  FullAnalysisRunResponse,
  JobTriggerResponse,
  LotamComparisonResultDto,
  LotamWinnerDto,
  MakeBidDecisionRequest,
  PaginatedResponse,
  ParsedDocumentResult,
  RiskAssessmentDto,
  StandardReferenceDto,
  TenderAnalysisDto,
  TenderDto,
  TenderIntelligenceDto,
  TenderProgressDto,
  TimelineMilestoneDto
} from '../models/workflow.models';

@Injectable({ providedIn: 'root' })
export class WorkflowService {
  private readonly apiBaseUrl = 'http://localhost:5000/api';

  constructor(private readonly http: HttpClient) {}

  getTenders(pageNumber = 1, pageSize = 50): Observable<PaginatedResponse<TenderDto>> {
    const params = new HttpParams().set('pageNumber', pageNumber).set('pageSize', pageSize);
    return this.http.get<PaginatedResponse<TenderDto>>(`${this.apiBaseUrl}/tenders`, { params });
  }

  createTender(payload: CreateTenderRequest): Observable<TenderDto> {
    return this.http.post<TenderDto>(`${this.apiBaseUrl}/tenders`, payload);
  }

  runFullAnalysis(tenderId: string): Observable<FullAnalysisRunResponse> {
    return this.http.post<FullAnalysisRunResponse>(`${this.apiBaseUrl}/TenderAnalysis/${tenderId}/run`, {});
  }

  getLatestAnalysis(tenderId: string): Observable<TenderAnalysisDto> {
    return this.http.get<TenderAnalysisDto>(`${this.apiBaseUrl}/TenderAnalysis/${tenderId}`);
  }

  getSummary(tenderId: string): Observable<{
    detailedSummary?: string;
    summaryGeneratedAt?: string;
    deadlineExtractionStatus?: string;
    extractedTenderDeadline?: string;
    extractedDeadlineConfidence?: number;
    extractionQualityScore?: number;
    extractionQualityBand?: string;
  }> {
    return this.http.get<{
      detailedSummary?: string;
      summaryGeneratedAt?: string;
      deadlineExtractionStatus?: string;
      extractedTenderDeadline?: string;
      extractedDeadlineConfidence?: number;
      extractionQualityScore?: number;
      extractionQualityBand?: string;
    }>(
      `${this.apiBaseUrl}/TenderAnalysis/${tenderId}/summary`
    );
  }

  downloadSummary(tenderId: string): Observable<Blob> {
    return this.http.get(`${this.apiBaseUrl}/TenderAnalysis/${tenderId}/summary/download`, {
      responseType: 'blob'
    });
  }

  triggerDocumentSummary(documentId: string): Observable<DocumentSummaryResponse> {
    return this.http.post<DocumentSummaryResponse>(`${this.apiBaseUrl}/Documents/${documentId}/summarize`, {});
  }

  getLatestCompliance(tenderId: string): Observable<ComplianceAssessmentDto> {
    return this.http.get<ComplianceAssessmentDto>(`${this.apiBaseUrl}/Compliance/${tenderId}/latest`);
  }

  assessCompliance(payload: AssessComplianceRequest): Observable<ComplianceAssessmentDto> {
    return this.http.post<ComplianceAssessmentDto>(`${this.apiBaseUrl}/Compliance/assess`, payload);
  }

  getLatestRisk(tenderId: string): Observable<RiskAssessmentDto> {
    return this.http.get<RiskAssessmentDto>(`${this.apiBaseUrl}/Risk/${tenderId}/latest`);
  }

  assessRisk(payload: AssessRiskRequest): Observable<RiskAssessmentDto> {
    return this.http.post<RiskAssessmentDto>(`${this.apiBaseUrl}/Risk/assess`, payload);
  }

  getLatestCost(tenderId: string): Observable<CostSheetDto> {
    return this.http.get<CostSheetDto>(`${this.apiBaseUrl}/Cost/${tenderId}/latest`);
  }

  estimateCost(payload: EstimateCostRequest): Observable<CostSheetDto> {
    return this.http.post<CostSheetDto>(`${this.apiBaseUrl}/Cost/estimate`, payload);
  }

  getLatestDecision(tenderId: string): Observable<BidDecisionDto> {
    return this.http.get<BidDecisionDto>(`${this.apiBaseUrl}/BidDecision/${tenderId}/latest`);
  }

  makeDecision(payload: MakeBidDecisionRequest): Observable<BidDecisionDto> {
    return this.http.post<BidDecisionDto>(`${this.apiBaseUrl}/BidDecision/make`, payload);
  }

  autoDecision(tenderId: string): Observable<BidDecisionDto> {
    return this.http.post<BidDecisionDto>(`${this.apiBaseUrl}/BidDecision/auto/${tenderId}`, {});
  }

  getTimeline(tenderId: string): Observable<TimelineMilestoneDto[]> {
    return this.http.get<TimelineMilestoneDto[]>(`${this.apiBaseUrl}/Timeline/tender/${tenderId}`);
  }

  getTenderProgress(tenderId: string): Observable<TenderProgressDto> {
    return this.http.get<TenderProgressDto>(`${this.apiBaseUrl}/Tenders/${tenderId}/progress`);
  }

  triggerTenderAnalysis(tenderId: string): Observable<JobTriggerResponse> {
    return this.http.post<JobTriggerResponse>(`${this.apiBaseUrl}/Tenders/${tenderId}/analyze`, {});
  }

  listDocumentsByTender(tenderId: string): Observable<DocumentDto[]> {
    return this.http.get<DocumentDto[]>(`${this.apiBaseUrl}/Documents/tender/${tenderId}`);
  }

  uploadDocument(tenderId: string, file: File, notes?: string): Observable<DocumentDto> {
    const formData = new FormData();
    formData.append('tenderId', tenderId);
    formData.append('file', file, file.name);
    if (notes) {
      formData.append('notes', notes);
    }

    return this.http.post<DocumentDto>(`${this.apiBaseUrl}/Documents/upload`, formData);
  }

  parseDocument(documentId: string): Observable<ParsedDocumentResult> {
    return this.http.post<ParsedDocumentResult>(`${this.apiBaseUrl}/Documents/${documentId}/parse`, {});
  }

  getInsights(tenderId: string, top = 5): Observable<TenderIntelligenceDto> {
    const params = new HttpParams().set('top', top);
    return this.http.get<TenderIntelligenceDto>(`${this.apiBaseUrl}/Intelligence/${tenderId}/insights`, { params });
  }

  analyzeLotam(tenderId: string, tenderDocument: File, lotamDocument: File, topWinners = 5): Observable<LotamComparisonResultDto> {
    const formData = new FormData();
    formData.append('tenderDocument', tenderDocument, tenderDocument.name);
    formData.append('lotamDocument', lotamDocument, lotamDocument.name);
    formData.append('topWinners', String(topWinners));

    return this.http.post<LotamComparisonResultDto>(`${this.apiBaseUrl}/Intelligence/${tenderId}/lotam/analyze`, formData);
  }

  getLotamWinners(tenderId: string, top = 5): Observable<LotamWinnerDto[]> {
    const params = new HttpParams().set('top', top);
    return this.http.get<LotamWinnerDto[]>(`${this.apiBaseUrl}/Intelligence/${tenderId}/lotam/winners`, { params });
  }

  getStandards(query?: string): Observable<StandardReferenceDto[]> {
    if (!query) {
      return this.http.get<StandardReferenceDto[]>(`${this.apiBaseUrl}/StandardsLibrary`);
    }

    return this.http.post<StandardReferenceDto[]>(`${this.apiBaseUrl}/StandardsLibrary/search`, { query });
  }

  getFeasibility(tenderId: string): Observable<FeasibilityAssessmentDto> {
    return this.http.get<FeasibilityAssessmentDto>(`${this.apiBaseUrl}/Feasibility/${tenderId}`);
  }

  getAuditLogs(take = 25): Observable<AuditLogDto[]> {
    const params = new HttpParams().set('take', take);
    return this.http.get<AuditLogDto[]>(`${this.apiBaseUrl}/Audit`, { params });
  }

  getDashboardSummary(): Observable<DashboardSummaryDto> {
    return this.http.get<DashboardSummaryDto>(`${this.apiBaseUrl}/Dashboard/summary`);
  }

  getPipeline(stage?: string): Observable<TenderProgressDto[]> {
    const params = stage ? new HttpParams().set('stage', stage) : undefined;
    return this.http.get<TenderProgressDto[]>(`${this.apiBaseUrl}/Dashboard/pipeline`, { params });
  }
}
