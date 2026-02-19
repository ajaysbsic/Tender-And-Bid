import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { TenderContextService } from '../../core/services/tender-context.service';
import { WorkflowService } from '../../core/services/workflow.service';
import { ComplianceAssessmentDto, TenderDto } from '../../core/models/workflow.models';

@Component({
  selector: 'app-compliance',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="grid">
      <h2>Compliance</h2>

      <article class="panel controls">
        <label for="compliance-tender">Tender</label>
        <select id="compliance-tender" [ngModel]="selectedTenderId()" (ngModelChange)="onTenderChange($event)">
          <option value="">Select a tender</option>
          <option *ngFor="let tender of tenders()" [value]="tender.id">{{ tender.projectName }}</option>
        </select>
        <button type="button" (click)="runAssessment()" [disabled]="!selectedTenderId() || loading()">Run Compliance</button>
      </article>

      <article class="panel" *ngIf="assessment() as item">
        <h3>Latest Compliance</h3>
        <p>Score: {{ item.complianceScore }}</p>
        <p>Status: {{ item.status }}</p>
        <p>Is Compliant: {{ item.isCompliant ? 'Yes' : 'No' }}</p>
        <p>Deviation Count: {{ item.deviationCount }}</p>

        <h4>Deviations</h4>
        <ul>
          <li *ngFor="let deviation of item.deviations || []">
            {{ deviation.severity }} - {{ deviation.ruleId }} - {{ deviation.description }}
          </li>
        </ul>
        <p *ngIf="(item.deviations || []).length === 0">No deviations recorded.</p>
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
export class ComplianceComponent implements OnInit {
  readonly tenders = signal<TenderDto[]>([]);
  readonly selectedTenderId = signal('');
  readonly assessment = signal<ComplianceAssessmentDto | null>(null);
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
    this.workflowService.assessCompliance({ tenderId }).subscribe({
      next: (result) => {
        this.assessment.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.error.set('Compliance assessment failed.');
      }
    });
  }

  private loadLatest(tenderId: string): void {
    if (!tenderId) {
      this.assessment.set(null);
      return;
    }

    this.workflowService.getLatestCompliance(tenderId).subscribe({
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
