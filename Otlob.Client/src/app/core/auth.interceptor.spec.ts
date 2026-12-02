import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';
import { Session } from './models';

function session(token: string, refreshToken: string, minutesLeft = 30): Session {
  return {
    email: 'shopper@example.test',
    displayName: 'Shopper',
    emailConfirmed: true,
    roles: [],
    token,
    tokenExpiresAt: new Date(Date.now() + minutesLeft * 60_000).toISOString(),
    refreshToken,
    refreshTokenExpiresAt: new Date(Date.now() + 14 * 86_400_000).toISOString(),
  };
}

describe('authInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;

  function setUp(stored: Session | null): void {
    localStorage.clear();
    if (stored) localStorage.setItem('otlob.session', JSON.stringify(stored));
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  }

  afterEach(() => backend.verify());

  it('sends the access token to the API', async () => {
    setUp(session('access-1', 'refresh-1'));
    const result = firstValueFrom(http.get('/api/orders'));

    const req = backend.expectOne('/api/orders');
    expect(req.request.headers.get('Authorization')).toBe('Bearer access-1');
    req.flush([]);
    await result;
  });

  it('refreshes once and retries after a 401', async () => {
    setUp(session('old', 'refresh-1'));
    const result = firstValueFrom(http.get<string[]>('/api/orders'));

    backend.expectOne('/api/orders').flush(null, { status: 401, statusText: 'Unauthorized' });
    const refresh = backend.expectOne('/api/account/refresh');
    expect(refresh.request.body).toEqual({ refreshToken: 'refresh-1' });
    refresh.flush(session('new', 'refresh-2'));

    const retry = backend.expectOne('/api/orders');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
    retry.flush(['ok']);

    expect(await result).toEqual(['ok']);
    expect(TestBed.inject(AuthService).refreshToken).toBe('refresh-2');
  });

  it('renews an expiring token before sending', async () => {
    setUp(session('expiring', 'refresh-1', 0));
    const result = firstValueFrom(http.get('/api/account'));

    backend.expectOne('/api/account/refresh').flush(session('fresh', 'refresh-2'));
    const req = backend.expectOne('/api/account');
    expect(req.request.headers.get('Authorization')).toBe('Bearer fresh');
    req.flush({});
    await result;
  });

  it('signs out when the refresh token is rejected', async () => {
    setUp(session('old', 'refresh-1'));
    const result = firstValueFrom(http.get('/api/orders')).catch((e) => e);

    backend.expectOne('/api/orders').flush(null, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne('/api/account/refresh').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect((await result).status).toBe(401);
    expect(TestBed.inject(AuthService).isLoggedIn()).toBe(false);
  });

  it("doesn't add tokens to non-API requests", async () => {
    setUp(session('access-1', 'refresh-1'));
    const result = firstValueFrom(http.get('/images/products/x.svg', { responseType: 'text' }));
    const req = backend.expectOne('/images/products/x.svg');
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush('');
    await result;
  });
});
