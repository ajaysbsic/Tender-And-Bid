import { Routes } from '@angular/router';
import { authGuard } from './core/guards/auth.guard';

export const appRoutes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  { path: 'login', loadComponent: () => import('./modules/auth/login.component').then((m) => m.LoginComponent) },
  { path: 'dashboard', canActivate: [authGuard], loadComponent: () => import('./modules/dashboard/dashboard.component').then((m) => m.DashboardComponent) },
  { path: 'documents', canActivate: [authGuard], loadComponent: () => import('./modules/documents/documents.component').then((m) => m.DocumentsComponent) },
  { path: 'workflow', canActivate: [authGuard], loadComponent: () => import('./modules/workflow/workflow.component').then((m) => m.WorkflowComponent) },
  { path: 'timeline', canActivate: [authGuard], loadComponent: () => import('./modules/timeline/timeline.component').then((m) => m.TimelineComponent) },
  { path: 'intelligence', canActivate: [authGuard], loadComponent: () => import('./modules/intelligence/intelligence.component').then((m) => m.IntelligenceComponent) },
  { path: 'lotam', canActivate: [authGuard], loadComponent: () => import('./modules/lotam/lotam.component').then((m) => m.LotamComponent) },
  { path: 'compliance', canActivate: [authGuard], loadComponent: () => import('./modules/compliance/compliance.component').then((m) => m.ComplianceComponent) },
  { path: 'risk', canActivate: [authGuard], loadComponent: () => import('./modules/risk/risk.component').then((m) => m.RiskComponent) },
  { path: 'cost', canActivate: [authGuard], loadComponent: () => import('./modules/cost/cost.component').then((m) => m.CostComponent) },
  { path: 'decision', canActivate: [authGuard], loadComponent: () => import('./modules/decision/decision.component').then((m) => m.DecisionComponent) },
  { path: 'summary', canActivate: [authGuard], loadComponent: () => import('./modules/summary/summary.component').then((m) => m.SummaryComponent) },
  { path: 'standards', canActivate: [authGuard], loadComponent: () => import('./modules/standards/standards.component').then((m) => m.StandardsComponent) },
  { path: 'feasibility', canActivate: [authGuard], loadComponent: () => import('./modules/feasibility/feasibility.component').then((m) => m.FeasibilityComponent) },
  { path: 'admin', canActivate: [authGuard], loadComponent: () => import('./modules/admin/admin.component').then((m) => m.AdminComponent) },
  { path: '**', redirectTo: 'dashboard' }
];
