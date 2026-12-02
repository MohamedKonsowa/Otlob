import { HttpErrorResponse, HttpEvent, HttpHandlerFn, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, finalize, map, Observable, of, shareReplay, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';
import { Session } from './models';

const AUTH_ENDPOINTS = /\/api\/account\/(login|register|refresh|logout)$/;

// One refresh at a time, shared by every request that needs it.
let refreshInFlight: Observable<Session> | null = null;

function refreshOnce(auth: AuthService): Observable<Session> {
  refreshInFlight ??= auth.refresh().pipe(
    finalize(() => (refreshInFlight = null)),
    shareReplay(1),
  );
  return refreshInFlight;
}

function withToken(req: HttpRequest<unknown>, token: string): HttpRequest<unknown> {
  return req.clone({ setHeaders: { Authorization: `Bearer ${token}` } });
}

// Adds the access token to API calls. Renews it first when it's about to expire,
// and once more if the API still answers 401.
export const authInterceptor: HttpInterceptorFn = (req: HttpRequest<unknown>, next: HttpHandlerFn): Observable<HttpEvent<unknown>> => {
  const auth = inject(AuthService);

  if (!req.url.startsWith('/api/') || AUTH_ENDPOINTS.test(req.url) || !auth.accessToken) {
    return next(req);
  }

  const send = (token: string): Observable<HttpEvent<unknown>> =>
    next(withToken(req, token)).pipe(
      catchError((error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 401 && auth.refreshToken) {
          return refreshOnce(auth).pipe(
            switchMap((session) => next(withToken(req, session.token))),
            catchError(() => throwError(() => error)),
          );
        }
        return throwError(() => error);
      }),
    );

  if (auth.accessTokenExpiring && auth.refreshToken) {
    return refreshOnce(auth).pipe(
      map((session): string | null => session.token),
      // The session couldn't be renewed (and was signed out): send without a token; public endpoints still work.
      catchError(() => of(null)),
      switchMap((token) => (token ? send(token) : next(req))),
    );
  }

  return send(auth.accessToken);
};
