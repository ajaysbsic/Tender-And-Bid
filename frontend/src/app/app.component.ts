import { CommonModule } from '@angular/common';
import { Component, computed } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';

import { AuthService } from './core/services/auth.service';

interface MenuItem {
  label: string;
  route: string;
  icon: string;
  adminOnly?: boolean;
}

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [CommonModule, RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="auth-layout" *ngIf="showAuthLayout(); else appShell">
      <router-outlet />
    </div>

    <ng-template #appShell>
      <div class="app-layout">
        <aside class="sidebar" *ngIf="isAuthenticated()">
          <a routerLink="/dashboard" class="brand">
            <span class="material-symbols-outlined">insights</span>
            <span>TABMS</span>
          </a>

          <nav class="menu">
            <a
              *ngFor="let item of menuItems"
              [routerLink]="item.route"
              routerLinkActive="active"
              [routerLinkActiveOptions]="{ exact: item.route === '/dashboard' }"
              class="menu-item"
              [class.hidden]="!canShow(item)">
              <span class="material-symbols-outlined">{{ item.icon }}</span>
              <span>{{ item.label }}</span>
            </a>
          </nav>

          <button type="button" class="logout" (click)="logout()">
            <span class="material-symbols-outlined">logout</span>
            <span>Logout</span>
          </button>
        </aside>

        <main class="content" [class.full]="!isAuthenticated()">
          <router-outlet />
        </main>
      </div>
    </ng-template>
  `,
  styles: [
    `
      .auth-layout {
        min-height: 100vh;
        display: grid;
        place-items: center;
        padding: 2rem;
      }

      .app-layout {
        min-height: 100vh;
        display: grid;
        grid-template-columns: 280px 1fr;
      }

      .sidebar {
        display: grid;
        grid-template-rows: auto 1fr auto;
        gap: 1rem;
        padding: 1rem;
        border-right: 1px solid var(--border-muted);
        background: linear-gradient(180deg, var(--surface-alt) 0%, var(--surface-elevated) 100%);
        position: sticky;
        top: 0;
        height: 100vh;
      }

      .brand {
        display: inline-flex;
        align-items: center;
        gap: .65rem;
        font-size: 1.15rem;
        font-weight: 700;
        text-decoration: none;
        color: var(--text-primary);
        padding: .6rem .8rem;
        border-radius: .75rem;
        background: rgba(124, 92, 255, 0.12);
      }

      .menu {
        display: grid;
        gap: .5rem;
        align-content: start;
      }

      .menu-item {
        display: flex;
        align-items: center;
        gap: .65rem;
        text-decoration: none;
        color: var(--text-secondary);
        padding: .65rem .8rem;
        border-radius: .65rem;
        border: 1px solid transparent;
        transition: all .2s ease;
      }

      .menu-item:hover {
        color: var(--text-primary);
        background: rgba(255, 255, 255, 0.04);
        border-color: var(--border-muted);
      }

      .menu-item.active {
        color: var(--text-primary);
        background: linear-gradient(90deg, rgba(124, 92, 255, 0.2), rgba(0, 194, 255, 0.14));
        border-color: rgba(124, 92, 255, 0.38);
      }

      .menu-item.hidden {
        display: none;
      }

      .logout {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        gap: .5rem;
        padding: .6rem .85rem;
        border-radius: .65rem;
        border: 1px solid var(--border-muted);
        color: var(--text-primary);
        background: transparent;
        cursor: pointer;
      }

      .content {
        padding: 1.25rem;
      }

      .content.full {
        max-width: 100%;
      }

      .material-symbols-outlined {
        font-variation-settings:
          'FILL' 0,
          'wght' 500,
          'GRAD' 0,
          'opsz' 20;
        font-size: 20px;
      }

      @media (max-width: 1024px) {
        .app-layout {
          grid-template-columns: 1fr;
        }

        .sidebar {
          position: static;
          height: auto;
          border-right: none;
          border-bottom: 1px solid var(--border-muted);
        }
      }
    `
  ]
})
export class AppComponent {
  readonly isAuthenticated = this.authService.isAuthenticated;
  readonly user = this.authService.user;
  readonly isAdmin = computed(() => {
    const roles = this.user()?.roles ?? [];
    return roles.some((role) => role.toLowerCase() === 'admin');
  });

  readonly menuItems: MenuItem[] = [
    { label: 'Dashboard', route: '/dashboard', icon: 'dashboard' },
    { label: 'Documents', route: '/documents', icon: 'description' },
    { label: 'Workflow', route: '/workflow', icon: 'device_hub' },
    { label: 'Timeline', route: '/timeline', icon: 'schedule' },
    { label: 'Intelligence', route: '/intelligence', icon: 'psychology' },
    { label: 'LOTAM', route: '/lotam', icon: 'compare_arrows' },
    { label: 'Compliance', route: '/compliance', icon: 'fact_check' },
    { label: 'Risk', route: '/risk', icon: 'warning' },
    { label: 'Cost', route: '/cost', icon: 'payments' },
    { label: 'Decision', route: '/decision', icon: 'gavel' },
    { label: 'Summary', route: '/summary', icon: 'article' },
    { label: 'Standards', route: '/standards', icon: 'menu_book' },
    { label: 'Feasibility', route: '/feasibility', icon: 'analytics' },
    { label: 'Admin', route: '/admin', icon: 'admin_panel_settings', adminOnly: true }
  ];

  currentUrl = this.router.url;

  constructor(
    private readonly authService: AuthService,
    private readonly router: Router
  ) {
    this.router.events
      .pipe(filter((event) => event instanceof NavigationEnd))
      .subscribe((event) => {
        this.currentUrl = (event as NavigationEnd).urlAfterRedirects;
      });
  }

  showAuthLayout(): boolean {
    return !this.isAuthenticated() || this.currentUrl.startsWith('/login');
  }

  canShow(item: MenuItem): boolean {
    return item.adminOnly ? this.isAdmin() : true;
  }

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
