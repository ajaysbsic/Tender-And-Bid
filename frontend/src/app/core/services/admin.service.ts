import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';

import {
  AIDecisionLogDto,
  AuditLogDto,
  FeatureFlagDto,
  RuleDefinitionDto,
  UpsertFeatureFlagRequest,
  UpsertRuleRequest
} from '../models/admin.models';

@Injectable({ providedIn: 'root' })
export class AdminService {
  private readonly baseUrl = 'http://localhost:5000/api/admin';

  constructor(private readonly http: HttpClient) {}

  getRules(ruleSet?: string): Observable<RuleDefinitionDto[]> {
    const params = ruleSet ? new HttpParams().set('ruleSet', ruleSet) : undefined;
    return this.http.get<RuleDefinitionDto[]>(`${this.baseUrl}/rules`, { params });
  }

  upsertRule(payload: UpsertRuleRequest): Observable<RuleDefinitionDto> {
    return this.http.post<RuleDefinitionDto>(`${this.baseUrl}/rules`, payload);
  }

  toggleRule(id: string, isActive: boolean): Observable<void> {
    const params = new HttpParams().set('isActive', isActive);
    return this.http.patch<void>(`${this.baseUrl}/rules/${id}/toggle`, null, { params });
  }

  getFeatureFlags(): Observable<FeatureFlagDto[]> {
    return this.http.get<FeatureFlagDto[]>(`${this.baseUrl}/feature-flags`);
  }

  upsertFeatureFlag(payload: UpsertFeatureFlagRequest): Observable<FeatureFlagDto> {
    return this.http.post<FeatureFlagDto>(`${this.baseUrl}/feature-flags`, payload);
  }

  getAuditLogs(take = 50): Observable<AuditLogDto[]> {
    const params = new HttpParams().set('take', take);
    return this.http.get<AuditLogDto[]>(`${this.baseUrl}/audit`, { params });
  }

  getAIDecisionLogs(take = 50): Observable<AIDecisionLogDto[]> {
    const params = new HttpParams().set('take', take);
    return this.http.get<AIDecisionLogDto[]>(`${this.baseUrl}/ai-decisions`, { params });
  }
}
