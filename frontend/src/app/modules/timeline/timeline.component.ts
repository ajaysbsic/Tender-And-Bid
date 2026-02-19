import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { TenderContextService } from '../../core/services/tender-context.service';
import { WorkflowService } from '../../core/services/workflow.service';
import { TenderDto, TimelineMilestoneDto } from '../../core/models/workflow.models';

@Component({
  selector: 'app-timeline',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="grid">
      <h2>Timeline</h2>

      <article class="panel">
        <label for="timeline-tender">Tender</label>
        <select id="timeline-tender" [ngModel]="selectedTenderId()" (ngModelChange)="onTenderChange($event)">
          <option value="">Select a tender</option>
          <option *ngFor="let tender of tenders()" [value]="tender.id">{{ tender.projectName }}</option>
        </select>
      </article>

      <article class="panel">
        <h3>Milestones</h3>
        <ul>
          <li *ngFor="let milestone of milestones()">
            {{ milestone.milestone }} - {{ milestone.status }} - {{ milestone.scheduledDate | date: 'mediumDate' }}
          </li>
        </ul>
        <p *ngIf="milestones().length === 0">No milestones found.</p>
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
export class TimelineComponent implements OnInit {
  readonly tenders = signal<TenderDto[]>([]);
  readonly milestones = signal<TimelineMilestoneDto[]>([]);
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
          this.loadTimeline(initialTenderId);
        }
      },
      error: () => this.tenders.set([])
    });
  }

  onTenderChange(tenderId: string): void {
    this.selectedTenderId.set(tenderId);
    this.tenderContextService.setSelectedTenderId(tenderId || null);
    this.loadTimeline(tenderId);
  }

  private loadTimeline(tenderId: string): void {
    if (!tenderId) {
      this.milestones.set([]);
      return;
    }

    this.workflowService.getTimeline(tenderId).subscribe({
      next: (data) => this.milestones.set(data),
      error: () => this.milestones.set([])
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
