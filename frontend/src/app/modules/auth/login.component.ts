import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';

import { AuthService } from '../../core/services/auth.service';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  template: `
    <section class="card">
      <div class="brand">
        <span class="material-symbols-outlined">insights</span>
        <h2>Welcome back to TABMS</h2>
      </div>
      <p class="subtitle">Sign in to continue tender analysis and bidding workflows.</p>

      <div class="mode-toggle">
        <button type="button" [class.active]="mode === 'login'" (click)="setMode('login')">Login</button>
        <button type="button" [class.active]="mode === 'register'" (click)="setMode('register')">Register</button>
        <button type="button" [class.active]="mode === 'forgot'" (click)="setMode('forgot')">Forgot Password</button>
      </div>

      <form *ngIf="mode === 'login'" [formGroup]="loginForm" (ngSubmit)="submitLogin()">
        <label>Email</label>
        <input type="email" formControlName="email" placeholder="admin@tabms.local" />

        <label>Password</label>
        <input type="password" formControlName="password" placeholder="Enter password" />

        <label>Tenant ID</label>
        <input type="text" formControlName="tenantId" placeholder="tenant-dev" />

        <button type="submit" [disabled]="loginForm.invalid || loading">Sign in</button>
      </form>

      <form *ngIf="mode === 'register'" [formGroup]="registerForm" (ngSubmit)="submitRegister()">
        <label>First Name</label>
        <input type="text" formControlName="firstName" placeholder="Ajay" />

        <label>Last Name</label>
        <input type="text" formControlName="lastName" placeholder="Kumar" />

        <label>Email</label>
        <input type="email" formControlName="email" placeholder="you@company.com" />

        <label>Password</label>
        <input type="password" formControlName="password" placeholder="At least 8 chars" />

        <label>Tenant ID</label>
        <input type="text" formControlName="tenantId" placeholder="tenant-dev" />

        <button type="submit" [disabled]="registerForm.invalid || loading">Create Account</button>
      </form>

      <form *ngIf="mode === 'forgot'" [formGroup]="forgotForm" (ngSubmit)="submitForgot()">
        <label>Email</label>
        <input type="email" formControlName="email" placeholder="you@company.com" />

        <label>Tenant ID</label>
        <input type="text" formControlName="tenantId" placeholder="tenant-dev" />

        <label>New Password</label>
        <input type="password" formControlName="newPassword" placeholder="New secure password" />

        <button type="submit" [disabled]="forgotForm.invalid || loading">Reset Password</button>
      </form>

      <p *ngIf="success" class="success">{{ success }}</p>
      <p *ngIf="error" class="error">{{ error }}</p>
    </section>
  `,
  styles: [
    `
      .card { max-width: 420px; margin: 2rem auto; display: grid; gap: .75rem; }
      .card {
        width: min(460px, 92vw);
        border-radius: 1rem;
        border: 1px solid var(--border-muted);
        background: linear-gradient(180deg, rgba(31, 39, 69, 0.88), rgba(18, 25, 48, 0.85));
        box-shadow: 0 14px 28px rgba(0, 0, 0, 0.24);
        padding: 1.25rem;
      }
      .brand { display: flex; align-items: center; gap: .65rem; }
      .subtitle { margin: 0; color: var(--text-secondary); }
      .mode-toggle {
        display: grid;
        grid-template-columns: repeat(3, minmax(0, 1fr));
        gap: .5rem;
        margin: .35rem 0 .4rem;
      }
      .mode-toggle button {
        background: rgba(255, 255, 255, 0.03);
      }
      .mode-toggle button.active {
        background: linear-gradient(90deg, rgba(124, 92, 255, 0.35), rgba(0, 194, 255, 0.3));
      }
      h2 { margin: 0; font-size: 1.15rem; }
      form { display: grid; gap: .6rem; }
      label { color: var(--text-secondary); font-size: .92rem; }
      input { padding: .6rem .7rem; }
      button { padding: .7rem 1rem; cursor: pointer; }
      button:disabled { opacity: .55; cursor: not-allowed; }
      .success { color: #86efac; margin: 0; }
      .error { color: var(--danger); }
      .material-symbols-outlined {
        font-variation-settings:
          'FILL' 0,
          'wght' 500,
          'GRAD' 0,
          'opsz' 20;
      }
    `
  ]
})
export class LoginComponent {
  mode: 'login' | 'register' | 'forgot' = 'login';
  loading = false;
  error: string | null = null;
  success: string | null = null;

  readonly loginForm = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
    tenantId: ['tenant-dev', [Validators.required]]
  });

  readonly registerForm = this.fb.nonNullable.group({
    firstName: ['', [Validators.required]],
    lastName: ['', [Validators.required]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
    tenantId: ['tenant-dev', [Validators.required]],
    roleName: ['User', [Validators.required]]
  });

  readonly forgotForm = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    tenantId: ['tenant-dev', [Validators.required]],
    newPassword: ['', [Validators.required, Validators.minLength(8)]]
  });

  constructor(
    private readonly fb: FormBuilder,
    private readonly authService: AuthService,
    private readonly router: Router
  ) {}

  setMode(mode: 'login' | 'register' | 'forgot'): void {
    this.mode = mode;
    this.error = null;
    this.success = null;
  }

  submitLogin(): void {
    if (this.loginForm.invalid || this.loading) {
      return;
    }

    this.loading = true;
    this.error = null;
    this.success = null;

    this.authService.login(this.loginForm.getRawValue()).subscribe({
      next: () => {
        this.loading = false;
        this.router.navigate(['/dashboard']);
      },
      error: () => {
        this.loading = false;
        this.error = 'Invalid credentials or tenant.';
      }
    });
  }

  submitRegister(): void {
    if (this.registerForm.invalid || this.loading) {
      return;
    }

    this.loading = true;
    this.error = null;
    this.success = null;

    const payload = this.registerForm.getRawValue();
    this.authService.register(payload).subscribe({
      next: () => {
        this.loading = false;
        this.success = 'Registration successful. Please login with your new account.';
        this.loginForm.patchValue({
          email: payload.email,
          tenantId: payload.tenantId,
          password: ''
        });
        this.setMode('login');
      },
      error: () => {
        this.loading = false;
        this.error = 'Registration failed. Please verify details or use a different email.';
      }
    });
  }

  submitForgot(): void {
    if (this.forgotForm.invalid || this.loading) {
      return;
    }

    this.loading = true;
    this.error = null;
    this.success = null;

    const payload = this.forgotForm.getRawValue();
    this.authService.forgotPassword(payload).subscribe({
      next: () => {
        this.loading = false;
        this.success = 'Password reset successful. Please login using your new password.';
        this.loginForm.patchValue({
          email: payload.email,
          tenantId: payload.tenantId,
          password: payload.newPassword
        });
        this.setMode('login');
      },
      error: () => {
        this.loading = false;
        this.error = 'Password reset failed. Please verify email and tenant ID.';
      }
    });
  }
}
