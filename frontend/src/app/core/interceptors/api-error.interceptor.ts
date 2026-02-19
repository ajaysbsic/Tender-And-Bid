import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, shareReplay, switchMap, throwError } from 'rxjs';

import { AuthService } from '../services/auth.service';
import { AuthenticationResponse } from '../models/auth.models';

let refreshInFlight$: Observable<AuthenticationResponse> | null = null;

const getRefreshStream = (authService: AuthService): Observable<AuthenticationResponse> => {
  if (!refreshInFlight$) {
    refreshInFlight$ = authService.refreshToken().pipe(
      shareReplay(1),
      finalize(() => {
        refreshInFlight$ = null;
      })
    );
  }

  return refreshInFlight$;
};

export const apiErrorInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const authService = inject(AuthService);

  const isAuthEndpoint =
    req.url.includes('/api/auth/login') ||
    req.url.includes('/api/auth/register') ||
    req.url.includes('/api/auth/refresh');

  return next(req).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status !== 401 || isAuthEndpoint) {
        return throwError(() => error);
      }

      return getRefreshStream(authService).pipe(
        switchMap(() => {
          const freshToken = authService.getAccessToken();
          const retriedRequest = freshToken
            ? req.clone({ setHeaders: { Authorization: `Bearer ${freshToken}` } })
            : req;

          return next(retriedRequest);
        }),
        catchError((refreshError) => {
          authService.logout().subscribe({
            next: () => undefined,
            error: () => undefined
          });
          router.navigate(['/login']);
          return throwError(() => refreshError);
        })
      );
    })
  );
};
