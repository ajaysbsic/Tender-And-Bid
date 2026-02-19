import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { TenderContextService } from '../../core/services/tender-context.service';
import { WorkflowService } from '../../core/services/workflow.service';
import { RiskAssessmentDto, TenderDto } from '../../core/models/workflow.models';

@Component({
  selector: 'app-risk',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="grid">
      <h2>Risk</h2>

      <article class="panel controls">
        <label for="risk-tender">Tender</label>
        <select id="risk-tender" [ngModel]="selectedTenderId()" (ngModelChange)="onTenderChange($event)">
          <option value="">Select a tender</option>
          <option *ngFor="let tender of tenders()" [value]="tender.id">{{ tender.projectName }}</option>
        </select>
        <button type="button" (click)="runAssessment()" [disabled]="!selectedTenderId() || loading()">Run Risk Assessment</button>
      </article>

      <article class="panel" *ngIf="assessment() as item">
        <h3>Latest Risk</h3>
        <p>Overall Score: {{ item.overallRiskScore }}</p>
        <p>Risk Level: {{ item.riskLevel }}</p>
        <p>Status: {{ item.status }}</p>
        <p>Risk Factors: {{ item.identifiedRiskCount }}</p>

        <h4>Top Factors</h4>
        <ul>
          <li *ngFor="let factor of item.riskFactors || []">
            {{ factor.riskType }} - {{ factor.riskScore }} (L: {{ factor.likelihoodScore }}, I: {{ factor.impactScore }})
          </li>
        </ul>
        <p *ngIf="(item.riskFactors || []).length === 0">No risk factors recorded.</p>
      </article>

      <p *ngIf="error()">{{ error() }}</p>
    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; }
      .panel { background: var(--surface-alt); border: 1px solid var(--surface); border-radius: .5rem; padding: 1rem; display: grid; gap: .5rem; }
      .controls { grid-template-columns: repeat(3, minmax(0, 1fr)); align-items: end; }
      select, button { padding: .5rem; }
      ul { margin: 0; padding-left: 1rem; }
      @media (max-width: 900px) { .controls { grid-template-columns: 1fr; } }
    `
  ]
})
export class RiskComponent implements OnInit {
  readonly tenders = signal<TenderDto[]>([]);
  readonly selectedTenderId = signal('');
  readonly assessment = signal<RiskAssessmentDto | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');

  constructor(
    private readonly workflowService: WorkflowService,
    private readonly tenderContextService: TenderContextService
  ) {}

  ngOnInit(): void {
    this.workflowService.getTenders().subscribe({
      next: (response) => {
        this.tenders.set(response.data);
        const initialTenderId = this.getInitialTenderId(response.data);
        if (initialTenderId) {
          this.selectedTenderId.set(initialTenderId);
          this.tenderContextService.setSelectedTenderId(initialTenderId);
          this.loadLatest(initialTenderId);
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

  runAssessment(): void {
    const tenderId = this.selectedTenderId();
    if (!tenderId) {
      return;
    }

    this.loading.set(true);
    this.error.set('');
    this.workflowService.assessRisk({ tenderId }).subscribe({
      next: (result) => {
        this.assessment.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.error.set('Risk assessment failed.');
      }
    });
  }

  private loadLatest(tenderId: string): void {
    if (!tenderId) {
      this.assessment.set(null);
      return;
    }

    this.workflowService.getLatestRisk(tenderId).subscribe({
      next: (result) => this.assessment.set(result),
      error: () => this.assessment.set(null)
    });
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
}
