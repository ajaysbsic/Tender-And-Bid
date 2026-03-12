import { Injectable, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, finalize, mapTo, tap, throwError } from 'rxjs';

import { AuthenticationResponse, ForgotPasswordRequest, LoginRequest, LogoutRequest, RefreshTokenRequest, RegisterRequest, UserDto } from '../models/auth.models';

const ACCESS_TOKEN_KEY = 'tabms.access-token';
const REFRESH_TOKEN_KEY = 'tabms.refresh-token';
const USER_KEY = 'tabms.user';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly apiBaseUrl = 'http://localhost:5000/api/auth';

  readonly user = signal<UserDto | null>(this.readUser());
  readonly isAuthenticated = signal<boolean>(!!this.getAccessToken());

  constructor(private readonly http: HttpClient) {}

  login(payload: LoginRequest): Observable<AuthenticationResponse> {
    return this.http.post<AuthenticationResponse>(`${this.apiBaseUrl}/login`, payload).pipe(
      tap((response) => this.persistSession(response))
    );
  }

  register(payload: RegisterRequest): Observable<UserDto> {
    return this.http.post<UserDto>(`${this.apiBaseUrl}/register`, payload);
  }

  forgotPassword(payload: ForgotPasswordRequest): Observable<void> {
    return this.http.post<void>(`${this.apiBaseUrl}/forgot-password`, payload);
  }

  refreshToken(): Observable<AuthenticationResponse> {
    const refreshToken = this.getRefreshToken();
    const tenantId = this.getTenantIdFromJwt(this.getAccessToken());

    if (!refreshToken || !tenantId) {
      return throwError(() => new Error('No refresh token or tenant context available'));
    }

    const payload: RefreshTokenRequest = {
      refreshToken,
      tenantId
    };

    return this.http.post<AuthenticationResponse>(`${this.apiBaseUrl}/refresh`, payload).pipe(
      tap((response) => this.persistSession(response))
    );
  }

  logout(revokeAllSessions = false): Observable<void> {
    const payload: LogoutRequest = {
      refreshToken: this.getRefreshToken() ?? undefined,
      revokeAllSessions
    };

    return this.http.post<void>(`${this.apiBaseUrl}/logout`, payload).pipe(
      mapTo(undefined),
      finalize(() => this.clearSession())
    );
  }

  getAccessToken(): string | null {
    return localStorage.getItem(ACCESS_TOKEN_KEY);
  }

  getRefreshToken(): string | null {
    return localStorage.getItem(REFRESH_TOKEN_KEY);
  }

  private persistSession(response: AuthenticationResponse): void {
    localStorage.setItem(ACCESS_TOKEN_KEY, response.accessToken);
    localStorage.setItem(REFRESH_TOKEN_KEY, response.refreshToken);
    localStorage.setItem(USER_KEY, JSON.stringify(response.user));

    this.user.set(response.user);
    this.isAuthenticated.set(true);
  }

  private clearSession(): void {
    localStorage.removeItem(ACCESS_TOKEN_KEY);
    localStorage.removeItem(REFRESH_TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
    this.user.set(null);
    this.isAuthenticated.set(false);
  }

  private getTenantIdFromJwt(token: string | null): string | null {
    if (!token) {
      return null;
    }

    try {
      const payload = JSON.parse(atob(token.split('.')[1] ?? '')) as Record<string, string>;
      return payload['TenantId'] ?? payload['tenantId'] ?? null;
    } catch {
      return null;
    }
  }

  private readUser(): UserDto | null {
    const raw = localStorage.getItem(USER_KEY);
    if (!raw) {
      return null;
    }

    try {
      return JSON.parse(raw) as UserDto;
    } catch {
      return null;
    }
  }
}
