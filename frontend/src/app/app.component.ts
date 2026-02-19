import { Component } from '@angular/core';
import { Router, RouterLink, RouterOutlet } from '@angular/router';

import { AuthService } from './core/services/auth.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink],
  template: `
    <div class="layout">
      <header class="header">
        <a routerLink="/" class="brand">TABMS</a>
        <nav>
          <a routerLink="/login">Login</a>
          <a routerLink="/dashboard">Dashboard</a>
          <a routerLink="/documents">Documents</a>
          <a routerLink="/workflow">Workflow</a>
          <a routerLink="/timeline">Timeline</a>
          <a routerLink="/intelligence">Intelligence</a>
          <a routerLink="/lotam">LOTAM</a>
          <a routerLink="/compliance">Compliance</a>
          <a routerLink="/risk">Risk</a>
          <a routerLink="/cost">Cost</a>
          <a routerLink="/decision">Decision</a>
          <a routerLink="/standards">Standards</a>
          <a routerLink="/feasibility">Feasibility</a>
          <a routerLink="/admin">Admin</a>
          <button type="button" (click)="logout()">Logout</button>
        </nav>
      </header>
      <main class="main">
        <router-outlet />
      </main>
    </div>
  `,
  styles: [
    `
      .layout { min-height: 100vh; }
      .header { display: flex; justify-content: space-between; padding: 1rem; border-bottom: 1px solid #2a2a2a; }
      .brand { font-weight: 700; }
      nav { display: flex; gap: 1rem; }
      .main { padding: 1rem; }
      a { color: inherit; text-decoration: none; }
      button { background: transparent; border: 1px solid #2a2a2a; color: inherit; padding: .35rem .6rem; cursor: pointer; }
    `
  ]
})
export class AppComponent {
  constructor(
    private readonly authService: AuthService,
    private readonly router: Router
  ) {}

  logout(): void {
    this.authService.logout().subscribe({
      next: () => {
        this.router.navigate(['/login']);
      },
      error: () => {
        this.router.navigate(['/login']);
      }
    });
  }
}
