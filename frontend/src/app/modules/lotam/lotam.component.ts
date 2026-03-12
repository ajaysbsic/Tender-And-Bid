import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { CreateTenderRequest, LotamComparisonResultDto, TenderDto } from '../../core/models/workflow.models';
import { TenderContextService } from '../../core/services/tender-context.service';
import { WorkflowService } from '../../core/services/workflow.service';

@Component({
  selector: 'app-lotam',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="grid">
      <h2>LOTAM Comparison</h2>

      <article class="panel">
        <h3>Upload-first LOTAM analysis</h3>
        <p class="muted">Upload tender + LOTAM files directly. If no tender is selected, the system auto-creates an internal Saudi analysis record.</p>

        <label for="lotam-tender">Tender</label>
        <select id="lotam-tender" [ngModel]="selectedTenderId()" (ngModelChange)="onTenderChange($event)">
          <option value="">Auto-create from uploaded files</option>
          <option *ngFor="let tender of tenders()" [value]="tender.id">{{ tender.projectName }} ({{ tender.countryCode }})</option>
        </select>

        <p *ngIf="selectedTender() as tender">
          Selected country: <strong>{{ tender.countryCode || 'N/A' }}</strong>
        </p>

        <p class="muted" *ngIf="!isSaudiSelected() && selectedTenderId()">
          LOTAM is Saudi-only. Non-Saudi tenders use normal intelligence flow.
        </p>
      </article>

      <article class="panel">
        <h3>Upload for Comparison</h3>
        <label for="tender-file">Tender PDF/File</label>
        <input id="tender-file" type="file" (change)="onTenderFileSelected($event)" />

        <label for="lotam-file">LOTAM PDF/File</label>
        <input id="lotam-file" type="file" (change)="onLotamFileSelected($event)" />

        <label for="top-winners">Top winners</label>
        <input id="top-winners" type="number" min="1" max="10" [ngModel]="topWinners()" (ngModelChange)="topWinners.set($event)" />

        <button type="button" (click)="analyze()" [disabled]="!canAnalyze() || loading()">Run LOTAM Analysis</button>
      </article>

      <p *ngIf="error()">{{ error() }}</p>

      <article class="panel" *ngIf="result() as data">
        <h3>Result</h3>
        <p>LOTAM applied: {{ data.lotamApplied ? 'Yes' : 'No' }}</p>
        <p>Eligibility: <strong>{{ data.isEligible ? 'Eligible' : 'Not Eligible' }}</strong></p>
        <p>{{ data.eligibilitySummary }}</p>
        <p>Requirement match: {{ data.requirementMatchScore }}</p>
        <p>Confidence: {{ data.confidenceScore }}</p>
        <p>Evaluated companies: {{ data.evaluatedCompanyCount }}</p>
        <p>Eligible companies: {{ data.eligibleCompanyCount }}</p>
        <p *ngIf="data.fallbackFlowMessage">{{ data.fallbackFlowMessage }}</p>

        <h4>Key Factors</h4>
        <ul>
          <li *ngFor="let factor of data.keyFactors">{{ factor }}</li>
        </ul>

        <h4 *ngIf="data.ineligibilityReasons.length > 0">Ineligibility Reasons</h4>
        <ul *ngIf="data.ineligibilityReasons.length > 0">
          <li *ngFor="let reason of data.ineligibilityReasons">{{ reason }}</li>
        </ul>

        <h4>Eligible Companies</h4>
        <ul>
          <li *ngFor="let company of data.eligibleCompanies">
            <strong>{{ company.companyName }}</strong> - Match {{ company.matchScore }}
            <ul>
              <li *ngFor="let reason of company.reasons">{{ reason }}</li>
            </ul>
          </li>
          <li *ngIf="data.eligibleCompanies.length === 0">No eligible companies found in uploaded LOTAM list.</li>
        </ul>

        <h4>Company Evaluations</h4>
        <ul>
          <li *ngFor="let company of data.companyEvaluations">
            <strong>{{ company.companyName }}</strong> - {{ company.isEligible ? 'Eligible' : 'Not Eligible' }} - Match {{ company.matchScore }}
            <p *ngIf="company.missingRequirements.length > 0">Missing: {{ company.missingRequirements.slice(0, 3).join(' | ') }}</p>
          </li>
        </ul>

        <h4>Tender Document Extraction</h4>
        <p>Clauses: {{ data.tenderDocumentExtraction.clauseCount }}</p>
        <p>Source Types: {{ data.tenderDocumentExtraction.sourceTypes.join(', ') || 'N/A' }}</p>
        <p>Table Rows: {{ data.tenderDocumentExtraction.tableRowCount }}</p>
        <p>OCR Hook: {{ data.tenderDocumentExtraction.ocrHookTriggered ? 'Yes' : 'No' }}</p>
        <p>Fallback: {{ data.tenderDocumentExtraction.usedFallback ? 'Yes' : 'No' }}</p>
        <p>Quality: {{ data.tenderDocumentExtraction.extractionQualityBand }} ({{ data.tenderDocumentExtraction.extractionQualityScore }})</p>

        <h4>LOTAM Document Extraction</h4>
        <p>Clauses: {{ data.lotamDocumentExtraction.clauseCount }}</p>
        <p>Source Types: {{ data.lotamDocumentExtraction.sourceTypes.join(', ') || 'N/A' }}</p>
        <p>Table Rows: {{ data.lotamDocumentExtraction.tableRowCount }}</p>
        <p>OCR Hook: {{ data.lotamDocumentExtraction.ocrHookTriggered ? 'Yes' : 'No' }}</p>
        <p>Fallback: {{ data.lotamDocumentExtraction.usedFallback ? 'Yes' : 'No' }}</p>
        <p>Quality: {{ data.lotamDocumentExtraction.extractionQualityBand }} ({{ data.lotamDocumentExtraction.extractionQualityScore }})</p>
      </article>

    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; }
      .panel { background: var(--surface-alt); border: 1px solid var(--surface); border-radius: .5rem; padding: 1rem; display: grid; gap: .5rem; }
      select, input, button { padding: .5rem; }
      ul { margin: 0; padding-left: 1rem; }
      .muted { opacity: .8; }
    `
  ]
})
export class LotamComponent implements OnInit {
  readonly tenders = signal<TenderDto[]>([]);
  readonly selectedTenderId = signal('');
  readonly selectedTender = signal<TenderDto | null>(null);
  readonly result = signal<LotamComparisonResultDto | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly topWinners = signal(5);

  private tenderFile: File | null = null;
  private lotamFile: File | null = null;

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
          this.onTenderChange(initialTenderId);
        }
      },
      error: () => this.tenders.set([])
    });
  }

  onTenderChange(tenderId: string): void {
    this.selectedTenderId.set(tenderId);
    this.tenderContextService.setSelectedTenderId(tenderId || null);
    this.result.set(null);
    this.tenderFile = null;
    this.lotamFile = null;

    const current = this.tenders().find((item) => item.id === tenderId) ?? null;
    this.selectedTender.set(current);

    if (!tenderId) {
      return;
    }

    if (!this.isSaudiSelected()) {
      return;
    }
  }

  onTenderFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.tenderFile = input.files && input.files.length > 0 ? input.files[0] : null;
  }

  onLotamFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.lotamFile = input.files && input.files.length > 0 ? input.files[0] : null;
  }

  canAnalyze(): boolean {
    return !!this.tenderFile && !!this.lotamFile;
  }

  isSaudiSelected(): boolean {
    const country = this.selectedTender()?.countryCode ?? '';
    return country.toUpperCase() === 'SA';
  }

  analyze(): void {
    if (!this.canAnalyze() || !this.tenderFile || !this.lotamFile) {
      return;
    }

    this.loading.set(true);
    this.error.set('');

    const selectedTenderId = this.selectedTenderId();
    if (selectedTenderId) {
      this.runLotamAnalysis(selectedTenderId, this.tenderFile, this.lotamFile);
      return;
    }

    const payload = this.buildLotamTenderPayload(this.tenderFile.name);
    this.workflowService.createTender(payload).subscribe({
      next: (createdTender) => {
        this.tenders.set([createdTender, ...this.tenders()]);
        this.selectedTenderId.set(createdTender.id);
        this.tenderContextService.setSelectedTenderId(createdTender.id);
        this.selectedTender.set(createdTender);
        this.runLotamAnalysis(createdTender.id, this.tenderFile!, this.lotamFile!);
      },
      error: () => {
        this.loading.set(false);
        this.result.set(null);
        this.error.set('Failed to initialize LOTAM analysis record.');
      }
    });
  }

  private runLotamAnalysis(tenderId: string, tenderFile: File, lotamFile: File): void {
    this.workflowService.analyzeLotam(tenderId, tenderFile, lotamFile, this.topWinners()).subscribe({
      next: (data) => {
        this.result.set(data);
        this.loading.set(false);
      },
      error: () => {
        this.result.set(null);
        this.loading.set(false);
        this.error.set('LOTAM analysis failed.');
      }
    });
  }

  private buildLotamTenderPayload(fileName: string): CreateTenderRequest {
    const fallbackName = fileName.replace(/\.[^/.]+$/, '');
    return {
      projectName: `LOTAM Intake - ${fallbackName}`,
      budget: 1,
      industry: 'Government',
      countryCode: 'SA',
      description: 'Auto-created for LOTAM eligibility analysis.'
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
}
