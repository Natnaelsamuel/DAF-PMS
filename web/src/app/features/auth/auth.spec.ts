import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { App } from '../../app';
import { routes } from '../../routes';
import { messages } from '../../core/messages';

describe('Account screens', () => {
  let fixture: ComponentFixture<App>;
  let http: HttpTestingController;
  let root: HTMLElement;
  const endpoint = '/api/v1/auth/';
  const email = crypto.randomUUID() + '@example.invalid';
  const password = () => crypto.randomUUID() + 'Aa1!';

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    fixture = TestBed.createComponent(App);
    root = fixture.nativeElement;
    http = TestBed.inject(HttpTestingController);
    await TestBed.inject(Router).navigateByUrl('/sign-in');
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  // Let firstValueFrom and its caller settle before waiting for Angular's render.
  async function rendered() {
    await new Promise(resolve => setTimeout(resolve, 0));
    await fixture.whenStable();
  }

  function click(selector = 'form .primary') {
    root.querySelector<HTMLButtonElement>(selector)!.click();
    fixture.detectChanges();
  }

  function fill(id: string, value: string) {
    const input = root.querySelector<HTMLInputElement>('#' + id)!;
    input.value = value;
    input.dispatchEvent(new Event('input', { bubbles: true }));
  }

  it('verifies the representative before signing in and opening the company form', async () => {
    click('.register');
    fill('email', email);
    click();
    const start = http.expectOne(endpoint + 'start-registration');
    expect(start.request.body).toEqual({ email });
    start.flush(null, { status: 202, statusText: 'Accepted' });
    await rendered();
    const code = crypto.randomUUID();
    const newPassword = password();
    fill('code', code);
    fill('nextPassword', newPassword);
    click();
    const complete = http.expectOne(endpoint + 'complete-registration');
    expect(complete.request.body).toEqual({ email, code, newPassword });
    complete.flush(null);
    await rendered();
    const login = http.expectOne(endpoint + 'login');
    expect(login.request.body.password).toBe(newPassword);
    login.flush({ accessToken: crypto.randomUUID(), accessUntil: new Date(Date.now() + 600000) });
    await rendered();
    http.expectOne(endpoint + 'me').flush({
      email, platformStaff: false, companies: [], permissions: ['platform.session.read', 'platform.registrations.submit'],
    });
    await rendered();
    expect(TestBed.inject(Router).url).toBe('/registrations');
    expect(root.querySelector('a[href="/registration-review"]')).toBeNull();
    http.expectOne('/api/v1/registrations/form').flush({
      representative: 'required', phone: 'required', address: 'optional', license: 'hidden', website: 'hidden',
    });
    await rendered();
    http.expectOne('/api/v1/registrations?page=1').flush([]);
    await rendered();
    expect(root.querySelectorAll('form input')).toHaveLength(5);
    expect(root.querySelectorAll('form input[required]')).toHaveLength(4);
    expect(root.querySelector('form .primary:disabled')).toBeTruthy();
  });

  it('requests a fresh verification code and confirms an email before sign-in', async () => {
    click('.links .link');
    fill('email', email);
    click('.links .link');
    const resend = http.expectOne(endpoint + 'request-verification');
    expect(resend.request.body).toEqual({ email });
    resend.flush(null, { status: 202, statusText: 'Accepted' });
    await rendered();
    expect(root.textContent).toContain(messages.en.sent);
    const code = crypto.randomUUID();
    fill('code', code);
    click();
    const verify = http.expectOne(endpoint + 'verify-email');
    expect(verify.request.body).toEqual({ email, code });
    verify.flush(null);
    await rendered();
    expect(root.textContent).toContain(messages.en.verified);
    expect(root.querySelector('h1')?.textContent).toBe(messages.en.title);
  });

  it('keeps a reset code out of the URL, rejects a weak password and handles a rejected code', async () => {
    click('app-field .link');
    fill('email', email);
    click();
    http.expectOne(endpoint + 'forgot-password').flush(null, { status: 202, statusText: 'Accepted' });
    await rendered();
    const code = crypto.randomUUID();
    fill('code', code);
    fill('nextPassword', crypto.randomUUID().slice(0, 5));
    click();
    await rendered();
    expect(root.querySelector('[role=alert]')?.textContent).toContain(messages.en.rules);
    fill('nextPassword', password());
    click();
    const reset = http.expectOne(endpoint + 'reset-password');
    expect(reset.request.body.code).toBe(code);
    expect(TestBed.inject(Router).url).toBe('/sign-in');
    reset.flush({ code: 'invalid_confirmation' }, { status: 400, statusText: 'Bad Request' });
    await rendered();
    expect(root.textContent).toContain(messages.en.invalidCode);
    fill('code', crypto.randomUUID());
    click();
    http.expectOne(endpoint + 'reset-password').flush(null);
    await rendered();
    expect(root.textContent).toContain(messages.en.changed);
  });

  it('makes the replacement screen mandatory, then returns to sign-in', async () => {
    const temporary = password();
    fill('email', email);
    fill('password', temporary);
    click();
    http.expectOne(endpoint + 'login').flush({
      mustChangePassword: true, accessToken: crypto.randomUUID(), accessUntil: new Date(Date.now() + 600000),
    });
    await rendered();
    expect(root.textContent).toContain(messages.en.forced);
    expect(root.querySelector('nav')).toBeNull();
    fill('current', temporary);
    fill('nextPassword', password());
    click();
    http.expectOne(endpoint + 'change-password').flush(null);
    await rendered();
    expect(root.querySelector('h1')?.textContent).toBe(messages.en.title);
    expect(root.textContent).toContain(messages.en.changed);
  });

  it('shows only permitted links and translates the latest activity without refetching it', async () => {
    fill('email', email);
    fill('password', password());
    click();
    http.expectOne(endpoint + 'login').flush({
      accessToken: crypto.randomUUID(), accessUntil: new Date(Date.now() + 600000),
    });
    await Promise.resolve();
    http.expectOne(endpoint + 'me').flush({
      email, platformStaff: true, companies: [], permissions: ['platform.session.read', 'platform.staffaudit.read'],
    });
    await fixture.whenStable();
    expect(root.querySelectorAll('nav a')).toHaveLength(2);
    expect(root.querySelector('a[href="/users"]')).toBeNull();
    http.expectOne('/api/v1/staff-audit-logs?page=1').flush([
      { action: 'role.created', occurredAt: new Date().toISOString(), entityId: crypto.randomUUID() },
    ]);
    await rendered();
    expect(root.querySelector('table')?.textContent).toContain(messages.en['role.created']);
    click('app-language button');
    expect(root.querySelector('table')?.textContent).toContain(messages.am['role.created']);
  });
});
