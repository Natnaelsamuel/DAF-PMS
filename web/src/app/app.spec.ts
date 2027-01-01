import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { routes } from './routes';
import { Preferences } from './core/preferences';
import { App } from './app';
import { messages } from './core/messages';

describe('App', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('switches the page heading and document language in both directions', async () => {
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl('/sign-in');
    const root: HTMLElement = fixture.nativeElement;
    await fixture.whenStable();

    expect(root.querySelector('h1')?.textContent).toBe(messages.en.title);
    const button = root.querySelector('button')!;
    button.click();
    await fixture.whenStable();
    expect(root.querySelector('h1')?.textContent).toBe(messages.am.title);
    expect(document.documentElement.lang).toBe('am');

    button.click();
    await fixture.whenStable();
    expect(root.querySelector('h1')?.textContent).toBe(messages.en.title);
    expect(document.documentElement.lang).toBe('en');
  });

  it('renders the Ethiopian new year independently of language and saves the choice', async () => {
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl('/sign-in');
    await fixture.whenStable();
    const p = TestBed.inject(Preferences);
    const day = '2026-09-11T08:00:00Z';
    expect(p.date(day)).toContain('2026');
    const choice: HTMLSelectElement = fixture.nativeElement.querySelector('select');
    choice.value = 'ethiopic';
    choice.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(p.date(day)).toContain('2019');
    expect(p.language()).toBe('en');
    p.language.set('am');
    await fixture.whenStable();
    expect(p.date(day)).toContain('2019');
    expect(localStorage.getItem('calendar')).toBe('ethiopic');
  });

  it('guards deep links and validates the sign-in form without sending an invalid email', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/staff-users');
    await fixture.whenStable();
    expect(router.url).toBe('/sign-in');
    const root: HTMLElement = fixture.nativeElement;
    root.querySelector<HTMLButtonElement>('.primary')!.click();
    await fixture.whenStable();
    expect(root.querySelector('[role=alert]')?.textContent).toContain(messages.en.invalidEmail);
  });
});
