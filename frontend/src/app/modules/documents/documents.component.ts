import { Component, OnDestroy, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';

import { JobStatusService } from '../../core/services/job-status.service';
import { TenderContextService } from '../../core/services/tender-context.service';
import { WorkflowService } from '../../core/services/workflow.service';
import {
  CreateTenderRequest,
  DocumentDto,
  DocumentSummaryResponse,
  JobTriggerResponse,
  ParsedDocumentResult,
  TenderDto,
  TenderProgressDto,
  TenderStageUpdate
} from '../../core/models/workflow.models';

@Component({
  selector: 'app-documents',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
    <section class="grid">
      <h2>Documents & Parsing</h2>

      <article class="panel">
        <h3>Tender Intake</h3>
        <p class="muted">Upload a tender first. If no tender is selected, the system auto-creates an internal analysis record from this intake.</p>

        <label for="intake-project">Project name (optional)</label>
        <input id="intake-project" type="text" [(ngModel)]="intake.projectName" placeholder="Auto-derived from file name if empty" />

        <label for="intake-industry">Industry</label>
        <select id="intake-industry" [(ngModel)]="intake.industry">
          <option *ngFor="let industry of industries" [value]="industry">{{ industry }}</option>
        </select>

        <label for="intake-country">Country code</label>
        <input id="intake-country" type="text" [(ngModel)]="intake.countryCode" maxlength="2" placeholder="e.g. SA" />

      </article>

      <article class="panel controls">
        <label for="doc-tender">Tender</label>
        <select id="doc-tender" [ngModel]="selectedTenderId()" (ngModelChange)="onTenderChange($event)">
          <option value="">Auto-create from intake on upload</option>
          <option *ngFor="let tender of tenders()" [value]="tender.id">{{ tender.projectName }}</option>
        </select>

        <label for="notes">Notes</label>
        <input id="notes" type="text" [(ngModel)]="notes" placeholder="Optional notes" />

        <label for="doc-file">File</label>
        <input id="doc-file" type="file" (change)="onFileSelected($event)" />

        <button type="button" (click)="uploadSelectedFile()" [disabled]="!selectedFile() || loading()">Upload</button>
        <button type="button" (click)="triggerAnalysis()" [disabled]="!selectedTenderId() || loading()">Trigger Analysis</button>
        <p class="hint" *ngIf="!selectedTenderId()">No tender selected: upload will create an internal analysis record automatically.</p>
        <p class="hint" *ngIf="selectedTenderId() && !selectedFile()">Choose a file to enable upload.</p>
      </article>

      <article class="panel" *ngIf="progress() as p">
        <h3>Tender Progress</h3>
        <p>Stage: {{ p.currentStage }}</p>
        <p>Completion: {{ p.completionPercentage }}%</p>
        <p>Recommendation: {{ p.bidRecommendation || 'Pending' }}</p>
        <a [routerLink]="'/decision'" [queryParams]="{ tenderId: p.tenderId }">Open Decision Workspace</a>
      </article>

      <article class="panel" *ngIf="jobTrigger() as job">
        <h3>Analysis Job</h3>
        <p>Job Id: {{ job.jobId }}</p>
        <p>Status: {{ job.status }}</p>
      </article>

      <article class="panel two-col">
        <div>
          <h3>Documents</h3>
          <ul>
            <li *ngFor="let doc of documents()">
              <button type="button" (click)="parseDocument(doc.id)">Parse</button>
              <button type="button" (click)="summarizeDocument(doc.id)" [disabled]="loading()">Summarize</button>
              {{ doc.fileName }} - {{ doc.status }}
            </li>
          </ul>
          <p *ngIf="documents().length === 0">No documents uploaded yet.</p>
        </div>

        <div>
          <h3>Latest Summary</h3>
          <p *ngIf="summaryResult()?.summaryGeneratedAt">Generated: {{ summaryResult()?.summaryGeneratedAt | date: 'medium' }}</p>
          <p *ngIf="summaryTeaser">{{ summaryTeaser }}<span *ngIf="summaryTooLong">...</span></p>
          <p *ngIf="!summaryTeaser">No summary generated yet. Use Summarize on a document.</p>
          <a [routerLink]="'/summary'" [queryParams]="{ tenderId: selectedTenderId() }">Open Summary Workspace</a>

          <h4>Latest Parse Status</h4>
          <p>Document: {{ parseResult()?.documentId || 'N/A' }}</p>
          <p>Clause Count: {{ parseResult()?.clauseCount ?? 'N/A' }}</p>
        </div>
      </article>

      <article class="panel">
        <h3>Live Stage Updates</h3>
        <p>SignalR: {{ jobStatusService.connected() ? 'Connected' : 'Disconnected' }}</p>
        <ul>
          <li *ngFor="let update of filteredUpdates()">
            {{ update.stage }} - {{ update.status }} - {{ update.progress }}% - {{ update.message }}
          </li>
        </ul>
        <p *ngIf="filteredUpdates().length === 0">No live updates for selected tender.</p>
      </article>

      <p *ngIf="error()">{{ error() }}</p>
    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; }
      .panel { background: var(--surface-alt); border: 1px solid var(--surface); border-radius: .5rem; padding: 1rem; display: grid; gap: .5rem; }
      .controls { grid-template-columns: repeat(6, minmax(0, 1fr)); align-items: end; }
      .two-col { grid-template-columns: repeat(2, minmax(0, 1fr)); }
      select, input, button { padding: .5rem; }
      .hint { grid-column: 1 / -1; margin: 0; opacity: .8; }
      .muted { opacity: .8; margin: 0; }
      ul { margin: 0; padding-left: 1rem; }
      @media (max-width: 1200px) { .controls { grid-template-columns: 1fr; } .two-col { grid-template-columns: 1fr; } }
    `
  ]
})
export class DocumentsComponent implements OnInit, OnDestroy {
  readonly tenders = signal<TenderDto[]>([]);
  readonly selectedTenderId = signal('');
  readonly selectedFile = signal<File | null>(null);
  readonly documents = signal<DocumentDto[]>([]);
  readonly parseResult = signal<ParsedDocumentResult | null>(null);
  readonly summaryResult = signal<DocumentSummaryResponse | null>(null);
  readonly progress = signal<TenderProgressDto | null>(null);
  readonly jobTrigger = signal<JobTriggerResponse | null>(null);
  readonly filteredUpdates = signal<TenderStageUpdate[]>([]);
  readonly loading = signal(false);
  readonly error = signal('');

  readonly industries = ['IT', 'Healthcare', 'Finance', 'Manufacturing', 'Energy', 'Telecom', 'Retail', 'Logistics', 'Construction', 'Government'];

  notes = '';
  intake = {
    projectName: '',
    industry: 'IT',
    countryCode: 'SA'
  };
  private progressPollHandle: ReturnType<typeof setInterval> | null = null;

  constructor(
    private readonly workflowService: WorkflowService,
    readonly jobStatusService: JobStatusService,
    private readonly tenderContextService: TenderContextService
  ) {}

  ngOnInit(): void {
    this.jobStatusService.connect().catch(() => {
      this.error.set('SignalR connection failed.');
    });

    this.workflowService.getTenders().subscribe({
      next: (response) => {
        this.tenders.set(response.data);
        const initialTenderId = this.getInitialTenderId(response.data);
        if (initialTenderId) {
          this.selectedTenderId.set(initialTenderId);
          this.tenderContextService.setSelectedTenderId(initialTenderId);
          this.onTenderChange(initialTenderId);
        }
      },
      error: () => this.error.set('Unable to load tenders.')
    });

    this.progressPollHandle = setInterval(() => {
      const tenderId = this.selectedTenderId();
      if (tenderId) {
        this.refreshProgress(tenderId);
        this.syncUpdates(tenderId);
      }
    }, 3000);
  }

  ngOnDestroy(): void {
    if (this.progressPollHandle) {
      clearInterval(this.progressPollHandle);
      this.progressPollHandle = null;
    }
  }

  onTenderChange(tenderId: string): void {
    this.selectedTenderId.set(tenderId);
    this.tenderContextService.setSelectedTenderId(tenderId || null);
    this.jobTrigger.set(null);
    this.parseResult.set(null);
    this.summaryResult.set(null);

    if (!tenderId) {
      this.documents.set([]);
      this.progress.set(null);
      this.filteredUpdates.set([]);
      return;
    }

    void this.jobStatusService.subscribeToTender(tenderId);
    this.refreshDocuments(tenderId);
    this.refreshProgress(tenderId);
    this.syncUpdates(tenderId);
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.selectedFile.set(input.files && input.files.length > 0 ? input.files[0] : null);
  }

  uploadSelectedFile(): void {
    const file = this.selectedFile();

    if (!file) {
      return;
    }

    this.loading.set(true);
    this.error.set('');

    const selectedTenderId = this.selectedTenderId();
    if (selectedTenderId) {
      this.uploadToTender(selectedTenderId, file);
      return;
    }

    const payload = this.buildTenderPayload(file.name);
    this.workflowService.createTender(payload).subscribe({
      next: (createdTender) => {
        this.tenders.set([createdTender, ...this.tenders()]);
        this.selectedTenderId.set(createdTender.id);
        this.tenderContextService.setSelectedTenderId(createdTender.id);
        this.uploadToTender(createdTender.id, file);
      },
      error: () => {
        this.loading.set(false);
        this.error.set('Unable to initialize tender analysis record from uploaded file.');
      }
    });
  }

  parseDocument(documentId: string): void {
    this.loading.set(true);
    this.error.set('');

    this.workflowService.parseDocument(documentId).subscribe({
      next: (result) => {
        this.parseResult.set(result);
        this.loading.set(false);
        const tenderId = this.selectedTenderId();
        if (tenderId) {
          this.refreshDocuments(tenderId);
          this.refreshProgress(tenderId);
        }
      },
      error: () => {
        this.loading.set(false);
        this.error.set('Document parsing failed.');
      }
    });
  }

  triggerAnalysis(): void {
    const tenderId = this.selectedTenderId();
    if (!tenderId) {
      return;
    }

    this.loading.set(true);
    this.error.set('');

    this.workflowService.triggerTenderAnalysis(tenderId).subscribe({
      next: (result) => {
        this.jobTrigger.set(result);
        this.loading.set(false);
        this.refreshProgress(tenderId);
      },
      error: () => {
        this.loading.set(false);
        this.error.set('Failed to trigger analysis job.');
      }
    });
  }

  private refreshDocuments(tenderId: string): void {
    this.workflowService.listDocumentsByTender(tenderId).subscribe({
      next: (result) => this.documents.set(result),
      error: () => this.documents.set([])
    });
  }

  private refreshProgress(tenderId: string): void {
    this.workflowService.getTenderProgress(tenderId).subscribe({
      next: (result) => this.progress.set(result),
      error: () => this.progress.set(null)
    });
  }

  private syncUpdates(tenderId: string): void {
    const updates = this.jobStatusService.updates().filter((item) => item.tenderId === tenderId);
    this.filteredUpdates.set(updates);
  }

  summarizeDocument(documentId: string): void {
    this.loading.set(true);
    this.error.set('');

    this.workflowService.triggerDocumentSummary(documentId).subscribe({
      next: (result) => {
        this.summaryResult.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.error.set('Summary generation failed.');
      }
    });
  }

  private uploadToTender(tenderId: string, file: File): void {
    this.workflowService.uploadDocument(tenderId, file, this.notes || undefined).subscribe({
      next: () => {
        this.loading.set(false);
        this.selectedFile.set(null);
        this.notes = '';
        this.refreshDocuments(tenderId);
      },
      error: () => {
        this.loading.set(false);
        this.error.set('Document upload failed.');
      }
    });
  }

  private buildTenderPayload(fileName: string): CreateTenderRequest {
    const fallbackName = fileName.replace(/\.[^/.]+$/, '');
    const projectName = this.intake.projectName.trim() || `Tender - ${fallbackName}`;

    return {
      projectName,
      budget: 1,
      industry: this.intake.industry,
      countryCode: (this.intake.countryCode || 'SA').trim().toUpperCase(),
      description: 'Auto-created for tender analysis intake.'
    };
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
    return this.summaryResult()?.detailedSummary?.slice(0, 250) ?? '';
  }

  get summaryTooLong(): boolean {
    return (this.summaryResult()?.detailedSummary?.length ?? 0) > 250;
  }
}
