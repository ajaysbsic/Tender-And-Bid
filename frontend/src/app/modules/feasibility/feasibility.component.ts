import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { TenderContextService } from '../../core/services/tender-context.service';
import { WorkflowService } from '../../core/services/workflow.service';
import { FeasibilityAssessmentDto, TenderDto } from '../../core/models/workflow.models';

@Component({
  selector: 'app-feasibility',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="grid">
      <h2>Feasibility</h2>

      <article class="panel">
        <label for="feasibility-tender">Tender</label>
        <select id="feasibility-tender" [ngModel]="selectedTenderId()" (ngModelChange)="onTenderChange($event)">
          <option value="">Select a tender</option>
          <option *ngFor="let tender of tenders()" [value]="tender.id">{{ tender.projectName }}</option>
        </select>
      </article>

      <article class="panel" *ngIf="assessment() as item">
        <p>Technical: {{ item.technicalFeasibilityScore }}</p>
        <p>Commercial: {{ item.commercialFeasibilityScore }}</p>
        <p>Delivery: {{ item.deliveryFeasibilityScore }}</p>
        <p>Overall: {{ item.overallFeasibilityScore }}</p>
        <p>Recommendation: {{ item.recommendation }}</p>
      </article>
    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; }
      .panel { background: var(--surface-alt); border: 1px solid var(--surface); border-radius: .5rem; padding: 1rem; display: grid; gap: .5rem; }
      select { padding: .5rem; }
    `
  ]
})
export class FeasibilityComponent implements OnInit {
  readonly tenders = signal<TenderDto[]>([]);
  readonly assessment = signal<FeasibilityAssessmentDto | null>(null);
  readonly selectedTenderId = signal('');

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
          this.loadFeasibility(initialTenderId);
        }
      },
      error: () => this.tenders.set([])
    });
  }

  onTenderChange(tenderId: string): void {
    this.selectedTenderId.set(tenderId);
    this.tenderContextService.setSelectedTenderId(tenderId || null);
    this.loadFeasibility(tenderId);
  }

  private loadFeasibility(tenderId: string): void {
    if (!tenderId) {
      this.assessment.set(null);
      return;
    }

    this.workflowService.getFeasibility(tenderId).subscribe({
      next: (data) => this.assessment.set(data),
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
