import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { TenderContextService } from '../../core/services/tender-context.service';
import { WorkflowService } from '../../core/services/workflow.service';
import { TenderDto, TenderIntelligenceDto } from '../../core/models/workflow.models';

@Component({
  selector: 'app-intelligence',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="grid">
      <h2>Intelligence</h2>

      <article class="panel">
        <label for="intel-tender">Tender</label>
        <select id="intel-tender" [ngModel]="selectedTenderId()" (ngModelChange)="onTenderChange($event)">
          <option value="">Select a tender</option>
          <option *ngFor="let tender of tenders()" [value]="tender.id">{{ tender.projectName }}</option>
        </select>
      </article>

      <article class="panel" *ngIf="insight() as item">
        <h3>Summary</h3>
        <p>Similar tenders: {{ item.similarTenderCount }}</p>
        <p>Avg similarity: {{ item.averageSimilarityScore }}</p>

        <h3>Top Matches</h3>
        <ul>
          <li *ngFor="let similar of item.similarTenders">
            {{ similar.historicalProjectName }} - {{ similar.similarityScore }}
          </li>
        </ul>
      </article>
    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; }
      .panel { background: var(--surface-alt); border: 1px solid var(--surface); border-radius: .5rem; padding: 1rem; display: grid; gap: .5rem; }
      select { padding: .5rem; }
      ul { margin: 0; padding-left: 1rem; }
    `
  ]
})
export class IntelligenceComponent implements OnInit {
  readonly tenders = signal<TenderDto[]>([]);
  readonly insight = signal<TenderIntelligenceDto | null>(null);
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
          this.loadInsight(initialTenderId);
        }
      },
      error: () => this.tenders.set([])
    });
  }

  onTenderChange(tenderId: string): void {
    this.selectedTenderId.set(tenderId);
    this.tenderContextService.setSelectedTenderId(tenderId || null);
    this.loadInsight(tenderId);
  }

  private loadInsight(tenderId: string): void {
    if (!tenderId) {
      this.insight.set(null);
      return;
    }

    this.workflowService.getInsights(tenderId).subscribe({
      next: (data) => this.insight.set(data),
      error: () => this.insight.set(null)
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
