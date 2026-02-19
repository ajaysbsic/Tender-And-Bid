import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';

import { WorkflowService } from '../../core/services/workflow.service';
import { DashboardSummaryDto, TenderProgressDto } from '../../core/models/workflow.models';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <section class="grid">
      <h2>Dashboard</h2>

      <article class="panel" *ngIf="summary() as data">
        <p>Total Tenders: {{ data.totalTenders }}</p>
        <p>Active Tenders: {{ data.activeTenders }}</p>
        <p>Planned Bids: {{ data.plannedBids }}</p>
        <p>Average Win Probability: {{ data.averageWinProbability }}</p>
      </article>

      <article class="panel">
        <h3>Pipeline</h3>
        <ul>
          <li *ngFor="let item of pipeline()">
            {{ item.projectName }} - {{ item.currentStage }} - {{ item.completionPercentage }}%
            <a [routerLink]="'/decision'" [queryParams]="{ tenderId: item.tenderId }">Open Decision</a>
          </li>
        </ul>
        <p *ngIf="pipeline().length === 0">No active pipeline records found.</p>
      </article>

      <p *ngIf="error()">{{ error() }}</p>
    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; }
      .panel { background: var(--surface-alt); border: 1px solid var(--surface); border-radius: .5rem; padding: 1rem; }
      ul { margin: 0; padding-left: 1rem; }
    `
  ]
})
export class DashboardComponent implements OnInit {
  readonly summary = signal<DashboardSummaryDto | null>(null);
  readonly pipeline = signal<TenderProgressDto[]>([]);
  readonly error = signal('');

  constructor(private readonly workflowService: WorkflowService) {}

  ngOnInit(): void {
    this.workflowService.getDashboardSummary().subscribe({
      next: (result) => this.summary.set(result),
      error: () => this.error.set('Unable to load dashboard summary.')
    });

    this.workflowService.getPipeline().subscribe({
      next: (result) => this.pipeline.set(result),
      error: () => this.pipeline.set([])
    });
  }
}
