import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { catchError, Observable, tap, throwError } from 'rxjs';
import { Address, CurrentUser, Session } from './models';

const STORAGE_KEY = 'otlob.session';

// Holds the signed-in user's tokens (in localStorage, so they survive reloads and are shared across tabs).
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly session = signal<Session | null>(readStoredSession());

  readonly user = this.session.asReadonly();
  readonly isLoggedIn = computed(() => this.session() !== null);
  readonly isAdmin = computed(() => this.session()?.roles.includes('Admin') ?? false);

  constructor() {
    // Signing in or out in another tab updates this one.
    window.addEventListener('storage', (event) => {
      if (event.key === STORAGE_KEY) this.session.set(readStoredSession());
    });
  }

  get accessToken(): string | null {
    return this.session()?.token ?? null;
  }

  get refreshToken(): string | null {
    return this.session()?.refreshToken ?? null;
  }

  // True when the access token has expired or will within 30 seconds.
  get accessTokenExpiring(): boolean {
    const expiresAt = this.session()?.tokenExpiresAt;
    return !!expiresAt && new Date(expiresAt).getTime() - Date.now() < 30_000;
  }

  login(email: string, password: string): Observable<Session> {
    return this.http.post<Session>('/api/account/login', { email, password }).pipe(tap((s) => this.store(s)));
  }

  register(displayName: string, email: string, password: string): Observable<Session> {
    return this.http.post<Session>('/api/account/register', { displayName, email, password }).pipe(tap((s) => this.store(s)));
  }

  // Swaps the refresh token for new tokens. Signs out if the session can't be renewed.
  refresh(): Observable<Session> {
    const refreshToken = this.refreshToken;
    if (!refreshToken) return throwError(() => new Error('Not signed in'));

    return this.http.post<Session>('/api/account/refresh', { refreshToken }).pipe(
      tap((s) => this.store(s)),
      catchError((error) => {
        this.clear();
        return throwError(() => error);
      }),
    );
  }

  logout(): void {
    const refreshToken = this.refreshToken;
    this.clear();
    if (refreshToken) this.http.post('/api/account/logout', { refreshToken }).subscribe({ error: () => undefined });
  }

  me(): Observable<CurrentUser> {
    return this.http.get<CurrentUser>('/api/account').pipe(
      tap((user) => {
        const current = this.session();
        if (current) this.store({ ...current, displayName: user.displayName, emailConfirmed: user.emailConfirmed, roles: user.roles });
      }),
    );
  }

  changePassword(currentPassword: string, newPassword: string): Observable<Session> {
    return this.http.post<Session>('/api/account/change-password', { currentPassword, newPassword }).pipe(tap((s) => this.store(s)));
  }

  forgotPassword(email: string): Observable<void> {
    return this.http.post<void>('/api/account/forgot-password', { email });
  }

  resetPassword(email: string, token: string, newPassword: string): Observable<void> {
    return this.http.post<void>('/api/account/reset-password', { email, token, newPassword });
  }

  confirmEmail(userId: string, token: string): Observable<void> {
    return this.http.post<void>('/api/account/confirm-email', { userId, token }).pipe(
      tap(() => {
        const current = this.session();
        if (current) this.store({ ...current, emailConfirmed: true });
      }),
    );
  }

  resendConfirmation(): Observable<void> {
    return this.http.post<void>('/api/account/resend-confirmation', {});
  }

  getAddress(): Observable<Address> {
    return this.http.get<Address>('/api/account/address');
  }

  saveAddress(address: Address): Observable<Address> {
    return this.http.put<Address>('/api/account/address', address);
  }

  private store(session: Session): void {
    this.session.set(session);
    localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
  }

  private clear(): void {
    this.session.set(null);
    localStorage.removeItem(STORAGE_KEY);
  }
}

function readStoredSession(): Session | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return null;
    const session = JSON.parse(raw) as Session;
    if (new Date(session.refreshTokenExpiresAt).getTime() < Date.now()) {
      localStorage.removeItem(STORAGE_KEY);
      return null;
    }
    return session;
  } catch {
    return null;
  }
}
