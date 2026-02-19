import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { WorkflowService } from '../../core/services/workflow.service';
import { StandardReferenceDto } from '../../core/models/workflow.models';

@Component({
  selector: 'app-standards',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="grid">
      <h2>Standards Library</h2>

      <article class="panel">
        <div class="inline-form">
          <input type="text" [(ngModel)]="query" placeholder="Search by code, title, or domain" />
          <button type="button" (click)="search()">Search</button>
          <button type="button" (click)="loadAll()">Load All</button>
        </div>
      </article>

      <article class="panel">
        <ul>
          <li *ngFor="let item of standards()">
            {{ item.code }} - {{ item.title }} ({{ item.domain }})
          </li>
        </ul>
        <p *ngIf="standards().length === 0">No standards found.</p>
      </article>
    </section>
  `,
  styles: [
    `
      .grid { display: grid; gap: 1rem; }
      .panel { background: var(--surface-alt); border: 1px solid var(--surface); border-radius: .5rem; padding: 1rem; display: grid; gap: .5rem; }
      .inline-form { display: flex; gap: .5rem; }
      input, button { padding: .5rem; }
      ul { margin: 0; padding-left: 1rem; }
    `
  ]
})
export class StandardsComponent {
  readonly standards = signal<StandardReferenceDto[]>([]);
  query = '';

  constructor(private readonly workflowService: WorkflowService) {
    this.loadAll();
  }

  loadAll(): void {
    this.workflowService.getStandards().subscribe({
      next: (data) => this.standards.set(data),
      error: () => this.standards.set([])
    });
  }

  search(): void {
    const value = this.query.trim();
    this.workflowService.getStandards(value ? value : undefined).subscribe({
      next: (data) => this.standards.set(data),
      error: () => this.standards.set([])
    });
  }
}
