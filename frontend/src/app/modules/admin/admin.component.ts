import { CommonModule } from '@angular/common';
import { Component, OnInit } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { AdminService } from '../../core/services/admin.service';
import { AIDecisionLogDto, AuditLogDto, FeatureFlagDto, RuleDefinitionDto } from '../../core/models/admin.models';

@Component({
  selector: 'app-admin',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  template: `
    <section class="grid">
      <article class="panel">
        <h3>Rule Engine Controls</h3>
        <div class="toolbar">
          <input placeholder="Filter by Rule Set" [formControl]="ruleSetFilterControl" />
          <button type="button" (click)="loadRules(ruleSetFilterControl.value || undefined)">Apply Filter</button>
          <button type="button" (click)="clearRuleFilter()">Clear</button>
        </div>
        <form [formGroup]="ruleForm" (ngSubmit)="saveRule()" class="form">
          <input placeholder="Rule ID" formControlName="ruleId" />
          <input placeholder="Rule Set" formControlName="ruleSet" />
          <input placeholder="Description" formControlName="description" />
          <textarea placeholder="Rule Expression" formControlName="ruleExpression"></textarea>
          <button type="submit" [disabled]="ruleForm.invalid">Save Rule</button>
        </form>

        <ul>
          <li *ngFor="let rule of rules">
            <strong>{{ rule.ruleSet }}::{{ rule.ruleId }}</strong>
            <span> ({{ rule.severity }}) </span>
            <span>v{{ rule.version }}</span>
            <button (click)="toggleRule(rule)">{{ rule.isActive ? 'Disable' : 'Enable' }}</button>
          </li>
        </ul>
      </article>

      <article class="panel">
        <h3>Feature Toggle Controls</h3>
        <form [formGroup]="flagForm" (ngSubmit)="saveFlag()" class="form">
          <input placeholder="Feature Name" formControlName="featureName" />
          <input placeholder="Description" formControlName="description" />
          <label>
            Enabled
            <input type="checkbox" formControlName="isEnabled" />
          </label>
          <button type="submit" [disabled]="flagForm.invalid">Save Flag</button>
        </form>

        <ul>
          <li *ngFor="let flag of flags">
            <strong>{{ flag.featureName }}</strong> - {{ flag.isEnabled ? 'ON' : 'OFF' }}
          </li>
        </ul>
      </article>

      <article class="panel">
        <h3>AI Operations</h3>
        <div class="toolbar">
          <button type="button" (click)="refreshAll()">Reload All</button>
          <button type="button" (click)="loadAuditLogs()">Refresh Audit</button>
          <button type="button" (click)="loadAIDecisionLogs()">Refresh AI Decisions</button>
        </div>
        <p>Rules: {{ rules.length }} | Flags: {{ flags.length }} | Audit Logs: {{ filteredAuditLogs.length }} | AI Decisions: {{ aiDecisionLogs.length }}</p>
      </article>

      <article class="panel">
        <h3>Audit Trail</h3>
        <div class="toolbar">
          <input placeholder="Filter Event Type" [formControl]="auditEventFilterControl" (input)="applyAuditFilter()" />
          <input placeholder="Filter Entity Type" [formControl]="auditEntityFilterControl" (input)="applyAuditFilter()" />
          <button type="button" (click)="clearAuditFilter()">Clear</button>
        </div>
        <ul>
          <li *ngFor="let audit of filteredAuditLogs">
            <strong>{{ audit.eventType }}</strong>
            <span>{{ audit.entityType || 'N/A' }}</span>
            <span>{{ audit.createdAt | date: 'short' }}</span>
            <span>{{ audit.details || '' }}</span>
          </li>
        </ul>
      </article>

      <article class="panel">
        <h3>AI Decision Logs</h3>
        <ul>
          <li *ngFor="let item of aiDecisionLogs">
            <strong>{{ item.useCase }}</strong>
            <span>Confidence: {{ item.confidenceScore }}</span>
            <span>Tokens: {{ item.tokensUsed }}</span>
            <span>Model: {{ item.model || 'N/A' }}</span>
            <span>{{ item.createdAt | date: 'short' }}</span>
          </li>
        </ul>
      </article>
    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; grid-template-columns: repeat(auto-fit, minmax(320px, 1fr)); }
      .panel { padding: 1rem; border: 1px solid #2a2a2a; border-radius: 8px; }
      .toolbar { display: flex; gap: .5rem; flex-wrap: wrap; margin-bottom: .75rem; }
      .form { display: grid; gap: .5rem; margin-bottom: 1rem; }
      input, textarea { padding: .5rem; background: #1b1b1b; color: #f2f2f2; border: 1px solid #333; }
      button { padding: .5rem .75rem; }
      ul { list-style: none; padding: 0; margin: 0; display: grid; gap: .5rem; }
      li { display: flex; gap: .5rem; align-items: center; flex-wrap: wrap; }
    `
  ]
})
export class AdminComponent implements OnInit {
  rules: RuleDefinitionDto[] = [];
  flags: FeatureFlagDto[] = [];
  auditLogs: AuditLogDto[] = [];
  filteredAuditLogs: AuditLogDto[] = [];
  aiDecisionLogs: AIDecisionLogDto[] = [];

  readonly ruleSetFilterControl = this.fb.nonNullable.control('');
  readonly auditEventFilterControl = this.fb.nonNullable.control('');
  readonly auditEntityFilterControl = this.fb.nonNullable.control('');

  readonly ruleForm = this.fb.nonNullable.group({
    ruleId: ['', Validators.required],
    ruleSet: ['', Validators.required],
    description: ['', Validators.required],
    ruleExpression: ['', Validators.required],
    severity: ['Medium' as const],
    applicability: ['Mandatory'],
    costImpact: [0],
    isActive: [true]
  });

  readonly flagForm = this.fb.nonNullable.group({
    featureName: ['', Validators.required],
    description: [''],
    isEnabled: [true],
    rollout: ['All' as const],
    rolloutPercentage: [100],
    allowedUsers: [[] as string[]]
  });

  constructor(private readonly fb: FormBuilder, private readonly adminService: AdminService) {}

  ngOnInit(): void {
    this.refreshAll();
  }

  saveRule(): void {
    if (this.ruleForm.invalid) {
      return;
    }

    this.adminService.upsertRule(this.ruleForm.getRawValue()).subscribe({
      next: () => {
        this.ruleForm.reset({
          ruleId: '',
          ruleSet: '',
          description: '',
          ruleExpression: '',
          severity: 'Medium',
          applicability: 'Mandatory',
          costImpact: 0,
          isActive: true
        });
        this.loadRules(this.ruleSetFilterControl.value || undefined);
      }
    });
  }

  toggleRule(rule: RuleDefinitionDto): void {
    this.adminService.toggleRule(rule.id, !rule.isActive).subscribe({
      next: () => this.loadRules()
    });
  }

  saveFlag(): void {
    if (this.flagForm.invalid) {
      return;
    }

    this.adminService.upsertFeatureFlag(this.flagForm.getRawValue()).subscribe({
      next: () => {
        this.flagForm.reset({
          featureName: '',
          description: '',
          isEnabled: true,
          rollout: 'All',
          rolloutPercentage: 100,
          allowedUsers: []
        });
        this.loadFlags();
      }
    });
  }

  private reload(): void {
    this.loadRules();
    this.loadFlags();
    this.loadAuditLogs();
    this.loadAIDecisionLogs();
  }

  refreshAll(): void {
    this.reload();
  }

  clearRuleFilter(): void {
    this.ruleSetFilterControl.setValue('');
    this.loadRules();
  }

  applyAuditFilter(): void {
    const eventFilter = this.auditEventFilterControl.value.trim().toLowerCase();
    const entityFilter = this.auditEntityFilterControl.value.trim().toLowerCase();

    this.filteredAuditLogs = this.auditLogs.filter((item) => {
      const eventMatches = !eventFilter || item.eventType.toLowerCase().includes(eventFilter);
      const entityMatches = !entityFilter || (item.entityType || '').toLowerCase().includes(entityFilter);
      return eventMatches && entityMatches;
    });
  }

  clearAuditFilter(): void {
    this.auditEventFilterControl.setValue('');
    this.auditEntityFilterControl.setValue('');
    this.filteredAuditLogs = [...this.auditLogs];
  }

  loadRules(ruleSet?: string): void {
    this.adminService.getRules(ruleSet).subscribe({ next: (rules) => (this.rules = rules) });
  }

  private loadFlags(): void {
    this.adminService.getFeatureFlags().subscribe({ next: (flags) => (this.flags = flags) });
  }

  loadAuditLogs(): void {
    this.adminService.getAuditLogs(100).subscribe({
      next: (logs) => {
        this.auditLogs = logs;
        this.applyAuditFilter();
      }
    });
  }

  loadAIDecisionLogs(): void {
    this.adminService.getAIDecisionLogs(100).subscribe({
      next: (logs) => {
        this.aiDecisionLogs = logs;
      }
    });
  }
}
