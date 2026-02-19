import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';

import { WorkflowService } from '../../core/services/workflow.service';
import { TenderContextService } from '../../core/services/tender-context.service';
import { BidDecisionDto, TenderDto } from '../../core/models/workflow.models';

@Component({
  selector: 'app-decision',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="grid">
      <h2>Decision Engine</h2>

      <article class="panel controls">
        <label for="decision-tender">Tender</label>
        <select id="decision-tender" [ngModel]="selectedTenderId()" (ngModelChange)="onTenderChange($event)">
          <option value="">Select a tender</option>
          <option *ngFor="let tender of tenders()" [value]="tender.id">{{ tender.projectName }}</option>
        </select>

        <label for="recommendation">Recommendation</label>
        <select id="recommendation" [(ngModel)]="recommendation">
          <option value="Bid">Bid</option>
          <option value="No Bid">No Bid</option>
          <option value="Hold">Hold</option>
        </select>

        <label for="justification">Justification</label>
        <input id="justification" type="text" [(ngModel)]="justification" placeholder="Decision rationale" />

        <button type="button" (click)="runAutoDecision()" [disabled]="!selectedTenderId() || loading()">Auto Decide</button>
        <button type="button" (click)="runManualDecision()" [disabled]="!selectedTenderId() || loading()">Save Manual Decision</button>
      </article>

      <article class="panel" *ngIf="decision() as item">
        <h3>Latest Decision</h3>
        <p>Recommendation: {{ item.recommendation }}</p>
        <p>Overall Score: {{ item.overallScore }}</p>
        <p>Win Probability: {{ item.winProbability }}</p>
        <p>Status: {{ item.status }}</p>
      </article>

      <article class="panel" *ngIf="decision() as item">
        <h3>Why this decision</h3>
        <p>{{ item.justification || 'No explanation available.' }}</p>
        <ul>
          <li *ngFor="let factor of item.scoringFactors || []">
            {{ factor.factor }} - Score: {{ factor.score }}, Weight: {{ factor.weight }}
            <span *ngIf="factor.notes"> ({{ factor.notes }})</span>
          </li>
        </ul>
        <p *ngIf="(item.scoringFactors || []).length === 0">No scoring factors available.</p>
      </article>

      <p *ngIf="error()">{{ error() }}</p>
    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; }
      .panel { background: var(--surface-alt); border: 1px solid var(--surface); border-radius: .5rem; padding: 1rem; display: grid; gap: .5rem; }
      .controls { grid-template-columns: repeat(6, minmax(0, 1fr)); align-items: end; }
      select, input, button { padding: .5rem; }
      ul { margin: 0; padding-left: 1rem; }
      @media (max-width: 1100px) { .controls { grid-template-columns: 1fr; } }
    `
  ]
})
export class DecisionComponent implements OnInit {
  readonly tenders = signal<TenderDto[]>([]);
  readonly selectedTenderId = signal('');
  readonly decision = signal<BidDecisionDto | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');

  recommendation = 'Bid';
  justification = '';
  private preferredTenderId: string | null = null;

  constructor(
    private readonly workflowService: WorkflowService,
    private readonly route: ActivatedRoute,
    private readonly tenderContextService: TenderContextService
  ) {}

  ngOnInit(): void {
    this.route.queryParamMap.subscribe((params) => {
      this.preferredTenderId = params.get('tenderId');

      if (this.tenders().length > 0) {
        this.selectPreferredTender();
      }
    });

    this.workflowService.getTenders().subscribe({
      next: (response) => {
        this.tenders.set(response.data);
        if (response.data.length > 0) {
          this.selectPreferredTender();
        }
      },
      error: () => this.error.set('Unable to load tenders.')
    });
  }

  onTenderChange(tenderId: string): void {
    this.selectedTenderId.set(tenderId);
    this.tenderContextService.setSelectedTenderId(tenderId || null);
    this.loadLatest(tenderId);
  }

  runAutoDecision(): void {
    const tenderId = this.selectedTenderId();
    if (!tenderId) {
      return;
    }

    this.loading.set(true);
    this.error.set('');
    this.workflowService.autoDecision(tenderId).subscribe({
      next: (result) => {
        this.decision.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.error.set('Auto decision failed.');
      }
    });
  }

  runManualDecision(): void {
    const tenderId = this.selectedTenderId();
    if (!tenderId) {
      return;
    }

    this.loading.set(true);
    this.error.set('');
    this.workflowService.makeDecision({
      tenderId,
      recommendation: this.recommendation,
      justification: this.justification || undefined
    }).subscribe({
      next: (result) => {
        this.decision.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.error.set('Manual decision failed.');
      }
    });
  }

  private loadLatest(tenderId: string): void {
    if (!tenderId) {
      this.decision.set(null);
      return;
    }

    this.workflowService.getLatestDecision(tenderId).subscribe({
      next: (result) => {
        this.decision.set(result);
        if (result.justification) {
          this.justification = result.justification;
        }
        this.recommendation = result.recommendation;
      },
      error: () => this.decision.set(null)
    });
  }

  private selectPreferredTender(): void {
    const availableTenders = this.tenders();
    if (availableTenders.length === 0) {
      return;
    }

    const contextTenderId = this.tenderContextService.selectedTenderId();
    const hasPreferred = !!this.preferredTenderId && availableTenders.some((item) => item.id === this.preferredTenderId);
    const hasContext = !!contextTenderId && availableTenders.some((item) => item.id === contextTenderId);
    const selected = hasPreferred
      ? this.preferredTenderId!
      : hasContext
        ? contextTenderId!
        : availableTenders[0].id;

    this.selectedTenderId.set(selected);
    this.tenderContextService.setSelectedTenderId(selected);
    this.loadLatest(selected);
  }
}
