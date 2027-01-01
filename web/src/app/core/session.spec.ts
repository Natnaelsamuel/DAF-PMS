import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { routes } from '../routes';
import { Session } from './session';
import { pages } from './pages';

const auth = '/api/v1/auth/';
const profile = {
  platformStaff: false, companies: [], activeCompany: null, hasMore: false,
  permissions: ['platform.session.read', 'platform.users.read', 'platform.password.change'],
};
function tokens(mustChangePassword = false) {
  return {
    accessToken: crypto.randomUUID(), refreshToken: crypto.randomUUID(),
    accessUntil: new Date(Date.now() + 600000).toISOString(), mustChangePassword,
  };
}

describe('Session', () => {
  let session: Session;
  let http: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    });
    session = TestBed.inject(Session);
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => http.verify());

  async function login() {
    const data = tokens();
    const result = session.login(crypto.randomUUID() + '@example.invalid', crypto.randomUUID());
    http.expectOne(auth + 'login').flush(data);
    await Promise.resolve();
    const me = http.expectOne(auth + 'me');
    expect(me.request.headers.get('Authorization')).toBe('Bearer ' + data.accessToken);
    me.flush(profile);
    await result;
    return data;
  }

  it('limits a temporary password to replacement and requires a new sign-in', async () => {
    const secret = crypto.randomUUID();
    const result = session.login(crypto.randomUUID() + '@example.invalid', secret);
    http.expectOne(auth + 'login').flush(tokens(true));
    expect(await result).toBeNull();
    await router.navigateByUrl('/overview');
    expect(router.url).toBe('/change-password');
    const change = session.change(secret, crypto.randomUUID());
    http.expectOne(auth + 'change-password').flush(null);
    await change;
    expect(session.forced()).toBe(false);
    await router.navigateByUrl('/overview');
    expect(router.url).toBe('/sign-in');
  });

  it('uses the page permission map for navigation and denies staff routes to a member', async () => {
    await login();
    expect(pages.filter(page => session.allowed(page.permission)).map(page => page.path))
      .toEqual(['overview', 'users']);
    await router.navigateByUrl('/staff-users');
    expect(router.url).toBe('/overview');
    await router.navigateByUrl('/users');
    expect(router.url).toBe('/users');
  });

  it('rotates once for two concurrent failures and uses the new access token until logout', async () => {
    const first = await login();
    const url = '/api/v1/users';
    const results = Promise.all([session.get(url), session.get(url)]);
    const calls = http.match(url);
    expect(calls).toHaveLength(2);
    calls.forEach(call => call.flush({}, { status: 401, statusText: 'Unauthorized' }));
    await Promise.resolve();
    const refresh = http.expectOne(auth + 'refresh');
    expect(refresh.request.body.refreshToken).toBe(first.refreshToken);
    const second = tokens();
    refresh.flush(second);
    await new Promise(resolve => setTimeout(resolve, 0));
    const retries = http.match(url);
    expect(retries).toHaveLength(2);
    for (const retry of retries) {
      expect(retry.request.headers.get('Authorization')).toBe('Bearer ' + second.accessToken);
      retry.flush([]);
    }
    expect(await results).toEqual([[], []]);
    const end = session.logout();
    http.expectOne(auth + 'logout').flush(null);
    await end;
    expect(session.profile()).toBeNull();
    await expect(session.get(url)).rejects.toThrow();
  });

  it('refreshes before requesting data with a nearly expired access token', async () => {
    const result = session.login(crypto.randomUUID() + '@example.invalid', crypto.randomUUID());
    const first = tokens();
    http.expectOne(auth + 'login').flush({ ...first, accessUntil: new Date(Date.now() + 5000).toISOString() });
    await Promise.resolve();
    http.expectNone(auth + 'me');
    const second = tokens();
    http.expectOne(auth + 'refresh').flush(second);
    await new Promise(resolve => setTimeout(resolve, 0));
    const request = http.expectOne(auth + 'me');
    expect(request.request.headers.get('Authorization')).toBe('Bearer ' + second.accessToken);
    request.flush(profile);
    expect(await result).toEqual(profile);
  });

  it('clears the account when refresh fails and never sends a token outside the API', async () => {
    await login();
    await expect(session.get('https://example.invalid/')).rejects.toThrow();
    const result = session.get('/ready');
    http.expectOne('/ready').flush({}, { status: 401, statusText: 'Unauthorized' });
    await Promise.resolve();
    http.expectOne(auth + 'refresh').flush({}, { status: 401, statusText: 'Unauthorized' });
    await expect(result).rejects.toBeDefined();
    expect(session.profile()).toBeNull();
    expect(session.expired()).toBe(true);
  });

  it('ends the selection session before opening one company through the existing login API', async () => {
    const first = await login();
    const membershipId = crypto.randomUUID();
    const opening = session.login(crypto.randomUUID() + '@example.invalid', crypto.randomUUID(), membershipId);
    const end = http.expectOne(auth + 'logout');
    expect(end.request.headers.get('Authorization')).toBe('Bearer ' + first.accessToken);
    end.flush(null);
    await new Promise(resolve => setTimeout(resolve, 0));
    const start = http.expectOne(auth + 'login');
    expect(start.request.body.membershipId).toBe(membershipId);
    start.flush(tokens());
    await Promise.resolve();
    http.expectOne(auth + 'me').flush({ ...profile, activeCompany: { membershipId, name: 'Fixture' } });
    expect((await opening)?.activeCompany?.membershipId).toBe(membershipId);
  });
});
