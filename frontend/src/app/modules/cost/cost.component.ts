import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { TenderContextService } from '../../core/services/tender-context.service';
import { WorkflowService } from '../../core/services/workflow.service';
import { CostSheetDto, TenderDto } from '../../core/models/workflow.models';

@Component({
  selector: 'app-cost',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="grid">
      <h2>Cost Estimation</h2>

      <article class="panel controls">
        <label for="cost-tender">Tender</label>
        <select id="cost-tender" [ngModel]="selectedTenderId()" (ngModelChange)="onTenderChange($event)">
          <option value="">Select a tender</option>
          <option *ngFor="let tender of tenders()" [value]="tender.id">{{ tender.projectName }}</option>
        </select>

        <label for="margin">Margin %</label>
        <input id="margin" type="number" [(ngModel)]="marginPercentage" min="0" max="100" />

        <button type="button" (click)="runEstimation()" [disabled]="!selectedTenderId() || loading()">Estimate Cost</button>
      </article>

      <article class="panel" *ngIf="sheet() as item">
        <h3>Latest Cost Sheet</h3>
        <p>Project Cost: {{ item.projectCost }}</p>
        <p>Proposed Bid: {{ item.proposedBidPrice }}</p>
        <p>Margin: {{ item.proposedMargin }} ({{ item.marginPercentage }}%)</p>
        <p>Status: {{ item.status }}</p>

        <h4>Breakdown</h4>
        <ul>
          <li *ngFor="let line of item.breakdowns || []">
            {{ line.category }} - {{ line.description }} - {{ line.amount }}
          </li>
        </ul>
        <p *ngIf="(item.breakdowns || []).length === 0">No breakdown lines recorded.</p>
      </article>

      <p *ngIf="error()">{{ error() }}</p>
    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; }
      .panel { background: var(--surface-alt); border: 1px solid var(--surface); border-radius: .5rem; padding: 1rem; display: grid; gap: .5rem; }
      .controls { grid-template-columns: repeat(5, minmax(0, 1fr)); align-items: end; }
      select, input, button { padding: .5rem; }
      ul { margin: 0; padding-left: 1rem; }
      @media (max-width: 900px) { .controls { grid-template-columns: 1fr; } }
    `
  ]
})
export class CostComponent implements OnInit {
  readonly tenders = signal<TenderDto[]>([]);
  readonly selectedTenderId = signal('');
  readonly sheet = signal<CostSheetDto | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');

  marginPercentage = 12;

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

  runEstimation(): void {
    const tenderId = this.selectedTenderId();
    if (!tenderId) {
      return;
    }

    this.loading.set(true);
    this.error.set('');
    this.workflowService.estimateCost({
      tenderId,
      pricingStrategy: 'Standard',
      marginPercentage: this.marginPercentage
    }).subscribe({
      next: (result) => {
        this.sheet.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.error.set('Cost estimation failed.');
      }
    });
  }

  private loadLatest(tenderId: string): void {
    if (!tenderId) {
      this.sheet.set(null);
      return;
    }

    this.workflowService.getLatestCost(tenderId).subscribe({
      next: (result) => this.sheet.set(result),
      error: () => this.sheet.set(null)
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
