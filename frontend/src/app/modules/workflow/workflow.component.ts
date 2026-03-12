import { Component, OnDestroy, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';

import { WorkflowService } from '../../core/services/workflow.service';
import { JobStatusService } from '../../core/services/job-status.service';
import { TenderContextService } from '../../core/services/tender-context.service';
import {
  AuditLogDto,
  BidDecisionDto,
  ComplianceAssessmentDto,
  CostSheetDto,
  FeasibilityAssessmentDto,
  FullAnalysisRunResponse,
  RiskAssessmentDto,
  StandardReferenceDto,
  TenderAnalysisDto,
  TenderDto,
  TenderIntelligenceDto,
  TimelineMilestoneDto
} from '../../core/models/workflow.models';

@Component({
  selector: 'app-workflow',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
    <section class="grid">
      <header class="header-row">
        <h2>Analysis Workflow</h2>
        <div class="actions">
          <button type="button" (click)="loadSnapshot()" [disabled]="!selectedTenderId() || loading()">Refresh Snapshot</button>
          <button type="button" (click)="runFullAnalysis()" [disabled]="!selectedTenderId() || loading()">Run Full Analysis</button>
        </div>
      </header>

      <article class="panel">
        <label for="tender">Tender</label>
        <select id="tender" [ngModel]="selectedTenderId()" (ngModelChange)="onTenderSelected($event)">
          <option value="">Select a tender</option>
          <option *ngFor="let tender of tenders()" [value]="tender.id">
            {{ tender.projectName }} ({{ tender.status }})
          </option>
        </select>
        <p *ngIf="errorMessage()" class="error">{{ errorMessage() }}</p>
      </article>

      <article class="panel" *ngIf="runResult() as result">
        <h3>Run Result</h3>
        <p>Recommendation: {{ result.recommendation || 'Pending' }}</p>
        <p>Compliance Score: {{ result.complianceScore ?? 'N/A' }}</p>
        <p>Risk Score: {{ result.riskScore ?? 'N/A' }}</p>
        <p>Feasibility Score: {{ result.feasibilityScore ?? 'N/A' }}</p>
      </article>

      <article class="panel">
        <h3>Live Job Status</h3>
        <p>SignalR: {{ jobStatusService.connected() ? 'Connected' : 'Disconnected' }}</p>
        <ul>
          <li *ngFor="let update of jobStatusService.updates()">
            {{ update.stage }} - {{ update.status }} - {{ update.progress }}% - {{ update.message }}
          </li>
        </ul>
        <p *ngIf="jobStatusService.updates().length === 0">No live updates yet.</p>
      </article>

      <article class="panel two-col" *ngIf="selectedTenderId()">
        <div>
          <h3>Assessment Snapshot</h3>
          <div *ngIf="missingArtifacts.length > 0">
            <p>Not generated yet:</p>
            <ul>
              <li *ngFor="let artifact of missingArtifacts">{{ artifact }}</li>
            </ul>
          </div>
          <p>Fit Score: {{ latestAnalysis()?.fitScore ?? 'N/A' }}</p>
          <p>Compliance: {{ latestCompliance()?.complianceScore ?? 'N/A' }}</p>
          <p>Risk: {{ latestRisk()?.overallRiskScore ?? 'N/A' }} ({{ latestRisk()?.riskLevel || 'N/A' }})</p>
          <p>Bid Price: {{ latestCost()?.proposedBidPrice ?? 'N/A' }}</p>
          <p>Decision: {{ latestDecision()?.recommendation || 'N/A' }}</p>
          <p>Feasibility: {{ feasibility()?.overallFeasibilityScore ?? 'N/A' }}</p>
          <p>Deadline Extraction: {{ latestAnalysis()?.deadlineExtractionStatus || 'NotFound' }}</p>
          <p>Extracted Deadline: {{ latestAnalysis()?.extractedTenderDeadline ? (latestAnalysis()?.extractedTenderDeadline | date: 'medium') : 'Not Found' }}</p>
          <p>Extraction Quality: {{ latestAnalysis()?.extractionQualityBand || 'N/A' }} ({{ latestAnalysis()?.extractionQualityScore ?? 'N/A' }})</p>
          <div *ngIf="latestAnalysis()?.detailedSummary">
            <h4>Document Summary</h4>
            <p class="summary-teaser">
              {{ summaryTeaser }}<span *ngIf="summaryTooLong">...</span>
            </p>
            <button type="button" (click)="downloadSummary()">Download full summary</button>
          </div>
        </div>
        <div>
          <h3>Timeline</h3>
          <ul>
            <li *ngFor="let milestone of timeline()">
              {{ milestone.milestone }} - {{ milestone.status }} - {{ milestone.scheduledDate | date: 'mediumDate' }}
            </li>
          </ul>
          <p *ngIf="timeline().length === 0">No milestones available yet.</p>
        </div>
      </article>

      <article class="panel" *ngIf="intelligence() as insight">
        <h3>Intelligence</h3>
        <p>Similar tenders: {{ insight.similarTenderCount }}</p>
        <p>Avg similarity: {{ insight.averageSimilarityScore }}</p>
      </article>

      <article class="panel" *ngIf="latestDecision() as decision">
        <h3>Why this decision</h3>
        <p>Recommendation: {{ decision.recommendation }}</p>
        <p>Win probability: {{ decision.winProbability }}</p>
        <p>Overall score: {{ decision.overallScore }}</p>
        <p>Justification: {{ decision.justification || 'No explanation provided yet.' }}</p>
        <a [routerLink]="'/decision'" [queryParams]="{ tenderId: selectedTenderId() }">Open Decision Workspace</a>

        <div *ngIf="(decision.scoringFactors || []).length > 0" class="decision-factors">
          <h4>Scoring factors</h4>
          <ul>
            <li *ngFor="let factor of getVisibleScoringFactors(decision)">
              <strong>{{ factor.factor }}</strong>
              <span>Score: {{ factor.score }}</span>
              <span>Weight: {{ factor.weight }}</span>
              <span *ngIf="factor.notes">{{ factor.notes }}</span>
            </li>
          </ul>
          <button
            type="button"
            *ngIf="(decision.scoringFactors || []).length > 3"
            (click)="toggleDecisionFactorExpansion()"
          >
            {{ showAllDecisionFactors() ? 'Show less' : 'Show all factors' }}
          </button>
        </div>
      </article>

      <article class="panel two-col">
        <div>
          <h3>Standards Library</h3>
          <div class="inline-form">
            <input type="text" [(ngModel)]="standardsQuery" placeholder="Search standards" />
            <button type="button" (click)="loadStandards()">Search</button>
          </div>
          <ul>
            <li *ngFor="let standard of standards()">{{ standard.code }} - {{ standard.title }}</li>
          </ul>
        </div>
        <div>
          <h3>Recent Audit Logs</h3>
          <ul>
            <li *ngFor="let log of auditLogs()">{{ log.eventType }} - {{ log.createdAt | date: 'short' }}</li>
          </ul>
        </div>
      </article>
    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; }
      .header-row { display: flex; justify-content: space-between; align-items: center; gap: 1rem; }
      .actions { display: flex; gap: .5rem; }
      .panel { background: var(--surface-alt); border: 1px solid var(--surface); border-radius: .5rem; padding: 1rem; display: grid; gap: .5rem; }
      .two-col { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 1rem; }
      .decision-factors { display: grid; gap: .5rem; }
      .decision-factors li { display: grid; gap: .15rem; }
      .inline-form { display: flex; gap: .5rem; }
      input, select, button { padding: .5rem; }
      ul { margin: 0; padding-left: 1rem; }
      .error { margin: 0; }
      @media (max-width: 900px) {
        .two-col { grid-template-columns: 1fr; }
      }
    `
  ]
})
export class WorkflowComponent implements OnInit, OnDestroy {
  readonly tenders = signal<TenderDto[]>([]);
  readonly selectedTenderId = signal<string>('');
  readonly loading = signal(false);
  readonly errorMessage = signal<string>('');

  readonly runResult = signal<FullAnalysisRunResponse | null>(null);
  readonly latestAnalysis = signal<TenderAnalysisDto | null>(null);
  readonly latestCompliance = signal<ComplianceAssessmentDto | null>(null);
  readonly latestRisk = signal<RiskAssessmentDto | null>(null);
  readonly latestCost = signal<CostSheetDto | null>(null);
  readonly latestDecision = signal<BidDecisionDto | null>(null);
  readonly timeline = signal<TimelineMilestoneDto[]>([]);
  readonly intelligence = signal<TenderIntelligenceDto | null>(null);
  readonly feasibility = signal<FeasibilityAssessmentDto | null>(null);
  readonly standards = signal<StandardReferenceDto[]>([]);
  readonly auditLogs = signal<AuditLogDto[]>([]);
  readonly showAllDecisionFactors = signal(false);

  standardsQuery = '';

  constructor(
    private readonly workflowService: WorkflowService,
    readonly jobStatusService: JobStatusService,
    private readonly tenderContextService: TenderContextService
  ) {}

  ngOnInit(): void {
    this.jobStatusService.connect()
      .then(() => undefined)
      .catch(() => {
        this.errorMessage.set('SignalR connection failed.');
      });

    this.workflowService.getTenders().subscribe({
      next: (response) => {
        this.tenders.set(response.data);
        const initialTenderId = this.getInitialTenderId(response.data);
        if (initialTenderId) {
          this.selectedTenderId.set(initialTenderId);
          this.tenderContextService.setSelectedTenderId(initialTenderId);
          void this.jobStatusService.subscribeToTender(initialTenderId);
          this.loadSnapshot();
        }
      },
      error: () => {
        this.errorMessage.set('Unable to load tenders.');
      }
    });

    this.loadStandards();
    this.workflowService.getAuditLogs().subscribe({
      next: (logs) => this.auditLogs.set(logs),
      error: () => this.auditLogs.set([])
    });
  }

  ngOnDestroy(): void {
    void this.jobStatusService.disconnect();
  }

  onTenderSelected(tenderId: string): void {
    this.selectedTenderId.set(tenderId);
    this.tenderContextService.setSelectedTenderId(tenderId || null);
    this.showAllDecisionFactors.set(false);
    void this.jobStatusService.subscribeToTender(tenderId);
    this.loadSnapshot();
  }

  runFullAnalysis(): void {
    const tenderId = this.selectedTenderId();
    if (!tenderId) {
      return;
    }

    this.loading.set(true);
    this.errorMessage.set('');
    this.workflowService.runFullAnalysis(tenderId).subscribe({
      next: (result) => {
        this.runResult.set(result);
        this.showAllDecisionFactors.set(false);
        this.loadSnapshot();
      },
      error: () => {
        this.loading.set(false);
        this.errorMessage.set('Full analysis failed.');
      }
    });
  }

  loadSnapshot(): void {
    const tenderId = this.selectedTenderId();
    if (!tenderId) {
      return;
    }

    this.loading.set(true);
    // fetch analysis, which now includes summary fields
    this.errorMessage.set('');

    forkJoin({
      analysis: this.workflowService.getLatestAnalysis(tenderId).pipe(catchError(() => of(null))),
      compliance: this.workflowService.getLatestCompliance(tenderId).pipe(catchError(() => of(null))),
      risk: this.workflowService.getLatestRisk(tenderId).pipe(catchError(() => of(null))),
      cost: this.workflowService.getLatestCost(tenderId).pipe(catchError(() => of(null))),
      decision: this.workflowService.getLatestDecision(tenderId).pipe(catchError(() => of(null))),
      timeline: this.workflowService.getTimeline(tenderId).pipe(catchError(() => of([]))),
      insights: this.workflowService.getInsights(tenderId).pipe(catchError(() => of(null))),
      feasibility: this.workflowService.getFeasibility(tenderId).pipe(catchError(() => of(null)))
    }).subscribe({
      next: (result) => {
        this.latestAnalysis.set(result.analysis);
        this.latestCompliance.set(result.compliance);
        this.latestRisk.set(result.risk);
        this.latestCost.set(result.cost);
        this.latestDecision.set(result.decision);
        this.timeline.set(result.timeline);
        this.intelligence.set(result.insights);
        this.feasibility.set(result.feasibility);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.errorMessage.set('Unable to refresh workflow snapshot.');
      }
    });
  }

  toggleDecisionFactorExpansion(): void {
    this.showAllDecisionFactors.set(!this.showAllDecisionFactors());
  }

  downloadSummary(): void {
    const tenderId = this.selectedTenderId();
    if (!tenderId) {
      return;
    }

    this.workflowService.downloadSummary(tenderId).subscribe((blob) => {
      const url = window.URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = `tender-${tenderId}-summary.pdf`;
      anchor.click();
      window.URL.revokeObjectURL(url);
    });
  }

  getVisibleScoringFactors(decision: BidDecisionDto): NonNullable<BidDecisionDto['scoringFactors']> {
    const factors = decision.scoringFactors ?? [];
    if (this.showAllDecisionFactors()) {
      return factors;
    }

    return factors.slice(0, 3);
  }

  private getInitialTenderId(tenders: TenderDto[]): string | null {
    if (tenders.length === 0) {
      return null;
    }

    const contextTenderId = this.tenderContextService.selectedTenderId();
    if (contextTenderId && tenders.some((item) => item.id === contextTenderId)) {
      return contextTenderId;
    }

    return tenders[0].id;
  }

  get summaryTeaser(): string {
    return this.latestAnalysis()?.detailedSummary?.slice(0, 250) ?? '';
  }

  get summaryTooLong(): boolean {
    return (this.latestAnalysis()?.detailedSummary?.length ?? 0) > 250;
  }

  get missingArtifacts(): string[] {
    const missing: string[] = [];

    if (!this.latestAnalysis()) {
      missing.push('Tender analysis');
    }

    if (!this.latestCompliance()) {
      missing.push('Compliance assessment');
    }

    if (!this.latestRisk()) {
      missing.push('Risk assessment');
    }

    if (!this.latestCost()) {
      missing.push('Cost estimation');
    }

    if (!this.latestDecision()) {
      missing.push('Bid decision');
    }

    return missing;
  }

  loadStandards(): void {
    const query = this.standardsQuery.trim();
    this.workflowService.getStandards(query ? query : undefined).subscribe({
      next: (standards) => this.standards.set(standards),
      error: () => this.standards.set([])
    });
  }
}
