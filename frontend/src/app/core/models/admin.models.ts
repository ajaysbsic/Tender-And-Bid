export interface RuleDefinitionDto {
  id: string;
  ruleId: string;
  ruleSet: string;
  description: string;
  ruleExpression: string;
  severity: 'Critical' | 'High' | 'Medium' | 'Low';
  applicability: string;
  costImpact?: number;
  isActive: boolean;
  version: number;
}

export interface UpsertRuleRequest {
  ruleId: string;
  ruleSet: string;
  description: string;
  ruleExpression: string;
  severity: 'Critical' | 'High' | 'Medium' | 'Low';
  applicability: string;
  costImpact?: number;
  isActive: boolean;
}

export interface FeatureFlagDto {
  id: string;
  featureName: string;
  description?: string;
  isEnabled: boolean;
  rollout: 'All' | 'Percentage' | 'UserList' | 'Custom';
  rolloutPercentage: number;
  allowedUsers?: string[];
}

export interface UpsertFeatureFlagRequest {
  featureName: string;
  description?: string;
  isEnabled: boolean;
  rollout: 'All' | 'Percentage' | 'UserList' | 'Custom';
  rolloutPercentage: number;
  allowedUsers?: string[];
}

export interface AuditLogDto {
  id: string;
  eventType: string;
  userId?: string;
  entityType?: string;
  entityId?: string;
  details?: string;
  impactedEntity?: string;
  createdAt: string;
}

export interface AIDecisionLogDto {
  id: string;
  useCase: string;
  prompt: string;
  response: string;
  confidenceScore: number;
  tokensUsed: number;
  promptVersion: number;
  model?: string;
  feedbackRating?: string;
  cost?: number;
  createdAt: string;
}
