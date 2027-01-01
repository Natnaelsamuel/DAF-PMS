import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute } from '@angular/router';
import { Session } from '../../core/session';
import { pages, Page } from '../../core/pages';
import { RegistrationSettings } from './registration-settings';
import { Applications } from './applications';
import { Subscriptions } from './subscriptions';
import { CompanySetup } from './company-setup';
import { ActivityLog } from './activity';
import { Courtyard } from '../workspace/courtyard';
import { Preferences } from '../../core/preferences';

describe('Organization onboarding', () => {
  const plan = { id: 'plan', name: 'Fixture', currency: 'ETB', price: 10, termDays: 30, maxUsers: 3 };
  const version = 'AAAAAAAAAAE=';
  const rules = { version, representative: 'required', phone: 'optional', address: 'required',
    website: 'hidden', license: 'optional' };

  async function screen<T>(component: Type<T>, path: Page['path'], data: unknown) {
    localStorage.clear();
    const get = vi.fn(async (url: string) => url.includes('/plans?') ? [plan] : structuredClone(data));
    const save = vi.fn(async () => undefined);
    const page = pages.find(item => item.path === path);
    const companies = vi.fn(async () => undefined);
    TestBed.configureTestingModule({ providers: [
      { provide: Session, useValue: { get, save, companies } },
      { provide: ActivatedRoute, useValue: { snapshot: { data: { page } } } },
    ] });
    const fixture = TestBed.createComponent(component);
    if (component === CompanySetup) fixture.componentRef.setInput('settings', path === 'organization/settings');
    const root: HTMLElement = fixture.nativeElement;
    async function render() {
      await new Promise(resolve => setTimeout(resolve, 0));
      await fixture.whenStable();
    }
    function click(selector: string) {
      root.querySelector<HTMLButtonElement>(selector)!.click();
      fixture.detectChanges();
    }
    function fill(selector: string, value: string) {
      const field = root.querySelector<HTMLInputElement | HTMLSelectElement>(selector)!;
      field.value = value;
      field.dispatchEvent(new Event(field.tagName === 'SELECT' ? 'change' : 'input'));
      fixture.detectChanges();
    }
    await render();
    return { root, save, click, fill, render, companies };
  }

  it('previews hidden fields and saves the current configuration version', async () => {
    const { root, save, click, fill } = await screen(RegistrationSettings, 'registration-settings', rules);
    expect(root.querySelectorAll('app-registration-form input, app-registration-form .badge')).toHaveLength(7);
    fill('.setting select', 'hidden');
    expect(root.querySelectorAll('app-registration-form input, app-registration-form .badge')).toHaveLength(6);
    click('.primary');
    expect(save).toHaveBeenCalledWith('registration-settings', { ...rules, representative: 'hidden' }, 'PUT');
  });

  it('edits a required dropdown in both languages with a non-submitting full preview', async () => {
    const { root, save, click, fill, render } = await screen(RegistrationSettings, 'registration-settings', rules);
    click('.actions .quiet');
    expect(root.querySelector('.actions .primary:disabled')).toBeTruthy();
    fill('.custom .pair input', 'Region');
    fill('.custom .pair label:nth-child(2) input', 'ክልል');
    fill('.custom select', 'select');
    await render();
    expect(root.querySelectorAll('.custom .option')).toHaveLength(2);
    for (const [i, element] of Array.from(root.querySelectorAll<HTMLInputElement>('.option input')).entries()) {
      element.value = String(i);
      element.dispatchEvent(new Event('input'));
    }
    click('.check input');
    await render();
    expect(root.querySelector('app-registration-form select[required]')).toBeTruthy();
    expect(root.querySelectorAll('app-registration-form select option')).toHaveLength(3);
    expect(root.querySelector('app-registration-form')?.textContent).toContain('Region');
    click('.toolbar button');
    TestBed.inject(Preferences).language.set('am');
    await render();
    expect(root.querySelector('.preview.wide')?.textContent).toContain('ክልል');
    expect(root.querySelector('form button[type=submit]:disabled')).toBeTruthy();
    expect(save).not.toHaveBeenCalled();
    click('.toolbar button');
    click('fieldset.panel .primary');
    expect(save).toHaveBeenCalledWith('registration-settings', expect.objectContaining({
      customFields: [expect.objectContaining({ required: true, kind: 'select', label: { en: 'Region', am: 'ክልል' } })],
    }), 'PUT');
  });

  it('uses the legal name and refreshes the session after saving a previous display name', async () => {
    const { root, save, click, companies, render } = await screen(CompanySetup, 'organization/settings', {
      displayName: 'Alias', legalName: 'Original', version, organizationVersion: version,
      defaultCurrency: 'ETB', defaultLanguage: 'en', timeZone: 'Africa/Addis_Ababa',
    });
    expect(root.querySelector<HTMLInputElement>('input')?.value).toBe('Original');
    click('.link');
    click('.primary');
    await render();
    expect(save).toHaveBeenCalledWith('organization/settings', expect.objectContaining({
      displayName: 'Alias', version, organizationVersion: version,
    }), 'PUT');
    expect(companies).toHaveBeenCalledWith(1);
  });

  it('shows who changed a setting, when, and the before and after values', async () => {
    const actor = crypto.randomUUID() + '@example.invalid';
    const { root, click } = await screen(ActivityLog, 'audit-logs', [{
      actor, target: 'Fixture', action: 'settings.updated', occurredAt: '2027-01-01T08:10:30Z',
      changesJson: JSON.stringify({ legalName: { before: 'Original', after: 'New name' }, unknown: 'omit' }),
    }]);
    click('summary');
    const event = root.querySelector('details[open]')?.textContent;
    for (const value of [actor, 'Fixture', '08:10:30', 'Original', 'New name']) expect(event).toContain(value);
    expect(event).not.toContain('omit');
  });

  it('controls rain and night independently in the company courtyard', async () => {
    const { root, click } = await screen(Courtyard, 'overview', []);
    click('button:first-child');
    click('button:last-child');
    expect(root.classList.contains('rain')).toBe(true);
    expect(root.classList.contains('night')).toBe(true);
    click('button:first-child');
    expect(root.classList.contains('rain')).toBe(false);
    expect(root.classList.contains('night')).toBe(true);
  });

  it('requires a plan and sends only the plan and reviewed version for approval', async () => {
    const { root, save, click, fill, render } = await screen(Applications, 'registration-review', [
      { id: 'entry', version, name: 'Fixture', state: 'Pending', verifiedAtSubmission: new Date().toISOString() },
    ]);
    click('summary');
    click('details .primary');
    await render();
    expect(root.querySelector('.inset .primary:disabled')).toBeTruthy();
    fill('select', plan.id);
    click('.inset .primary');
    expect(save).toHaveBeenCalledWith('registration-review/entry/approve', { version, planId: plan.id });
  });

  it('requires an audit reason for renewal and keeps the entered date', async () => {
    const { root, save, click, fill, render } = await screen(Subscriptions, 'subscriptions', [
      { id: 'company', version, name: 'Fixture', status: 'Active', planId: plan.id, renewalDate: '2027-02-01' },
    ]);
    click('summary');
    click('.actions button:nth-child(2)');
    await render();
    expect(root.querySelector('.inset .primary:disabled')).toBeTruthy();
    fill('input[type=date]', '2027-03-01');
    fill('select', 'renewal');
    click('.inset .primary');
    expect(save).toHaveBeenCalledWith('subscriptions/company', {
      version, action: 'renew', reason: 'renewal', renewalDate: '2027-03-01', planId: null,
    }, 'PUT');
  });

  it('uses the signed-in organization and clears the temporary password after invitation', async () => {
    const { root, save, click, fill, render } = await screen(CompanySetup, 'users', []);
    const email = crypto.randomUUID() + '@example.invalid';
    const temporaryPassword = crypto.randomUUID() + 'Aa1!';
    fill('[type=email]', email);
    fill('[type=password]', temporaryPassword);
    click('.primary');
    expect(save).toHaveBeenCalledWith('users', { email, temporaryPassword });
    await render();
    expect(root.querySelector<HTMLInputElement>('[type=password]')?.value).toBe('');
  });
});
