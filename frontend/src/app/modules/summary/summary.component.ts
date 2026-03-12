import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';

import { TenderContextService } from '../../core/services/tender-context.service';
import { WorkflowService } from '../../core/services/workflow.service';
import { TenderDto } from '../../core/models/workflow.models';

@Component({
  selector: 'app-summary',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="grid">
      <h2>Tender Summary</h2>

      <article class="panel">
        <label for="summary-tender">Tender</label>
        <select id="summary-tender" [ngModel]="selectedTenderId()" (ngModelChange)="onTenderChange($event)">
          <option value="">Select a tender</option>
          <option *ngFor="let tender of tenders()" [value]="tender.id">{{ tender.projectName }}</option>
        </select>
      </article>

      <article class="panel" *ngIf="message()">
        <p>{{ message() }}</p>
      </article>

      <article class="panel" *ngIf="summary() as item">
        <p *ngIf="item.summaryGeneratedAt">Generated: {{ item.summaryGeneratedAt | date: 'medium' }}</p>
        <p>Deadline Extraction: {{ item.deadlineExtractionStatus || 'NotFound' }}</p>
        <p>Extracted Deadline: {{ item.extractedTenderDeadline ? (item.extractedTenderDeadline | date: 'medium') : 'Not Found' }}</p>
        <p>Extraction Quality: {{ item.extractionQualityBand || 'N/A' }} ({{ item.extractionQualityScore ?? 'N/A' }})</p>

        <button type="button" (click)="downloadSummary()" [disabled]="!selectedTenderId()">Download summary (PDF)</button>

        <h3>Summary Content</h3>
        <pre>{{ item.detailedSummary || 'No summary content available.' }}</pre>
      </article>
    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; }
      .panel { background: var(--surface-alt); border: 1px solid var(--surface); border-radius: .5rem; padding: 1rem; display: grid; gap: .5rem; }
      select, button { padding: .5rem; }
      pre {
        margin: 0;
        white-space: pre-wrap;
        word-break: break-word;
        max-height: 60vh;
        overflow: auto;
        padding: .75rem;
        border-radius: .5rem;
        background: rgba(255, 255, 255, 0.03);
      }
    `
  ]
})
export class SummaryComponent implements OnInit {
  readonly tenders = signal<TenderDto[]>([]);
  readonly selectedTenderId = signal('');
  readonly summary = signal<{
    detailedSummary?: string;
    summaryGeneratedAt?: string;
    deadlineExtractionStatus?: string;
    extractedTenderDeadline?: string;
    extractedDeadlineConfidence?: number;
    extractionQualityScore?: number;
    extractionQualityBand?: string;
  } | null>(null);
  readonly message = signal('');

  constructor(
    private readonly workflowService: WorkflowService,
    private readonly tenderContextService: TenderContextService,
    private readonly route: ActivatedRoute
  ) {}

  ngOnInit(): void {
    this.workflowService.getTenders().subscribe({
      next: (response) => {
        const tenderList = response.data;
        this.tenders.set(tenderList);

        const queryTenderId = this.route.snapshot.queryParamMap.get('tenderId');
        const contextTenderId = this.tenderContextService.selectedTenderId();

        const initialTenderId =
          (queryTenderId && tenderList.some((item) => item.id === queryTenderId) ? queryTenderId : null)
          ?? (contextTenderId && tenderList.some((item) => item.id === contextTenderId) ? contextTenderId : null)
          ?? (tenderList.length > 0 ? tenderList[0].id : null);

        if (initialTenderId) {
          this.selectedTenderId.set(initialTenderId);
          this.tenderContextService.setSelectedTenderId(initialTenderId);
          this.loadSummary(initialTenderId);
        }
      },
      error: () => {
        this.message.set('Unable to load tenders.');
      }
    });
  }

  onTenderChange(tenderId: string): void {
    this.selectedTenderId.set(tenderId);
    this.tenderContextService.setSelectedTenderId(tenderId || null);
    this.loadSummary(tenderId);
  }

  downloadSummary(): void {
    const tenderId = this.selectedTenderId();
    if (!tenderId) {
      return;
    }

    this.workflowService.downloadSummary(tenderId).subscribe({
      next: (blob) => {
        const url = window.URL.createObjectURL(blob);
        const anchor = document.createElement('a');
        anchor.href = url;
        anchor.download = `tender-${tenderId}-summary.pdf`;
        anchor.click();
        window.URL.revokeObjectURL(url);
      },
      error: () => {
        this.message.set('Summary PDF is not available yet.');
      }
    });
  }

  private loadSummary(tenderId: string): void {
    if (!tenderId) {
      this.summary.set(null);
      this.message.set('Select a tender to view summary.');
      return;
    }

    this.message.set('');
    this.workflowService.getSummary(tenderId).subscribe({
      next: (result) => {
        if (!result.detailedSummary) {
          this.summary.set(result);
          this.message.set('Summary is not generated yet for this tender.');
          return;
        }

        this.summary.set(result);
      },
      error: () => {
        this.summary.set(null);
        this.message.set('Summary is not generated yet for this tender.');
      }
    });
  }
}
