import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute } from '@angular/router';
import { Session } from '../../core/session';
import { pages, Page } from '../../core/pages';
import { RegistrationSettings } from './registration-settings';
import { Applications } from './applications';
import { Subscriptions } from './subscriptions';
import { CompanySetup } from './company-setup';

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
    TestBed.configureTestingModule({ providers: [
      { provide: Session, useValue: { get, save } },
      { provide: ActivatedRoute, useValue: { snapshot: { data: { page } } } },
    ] });
    const fixture = TestBed.createComponent(component);
    if (path === 'users') fixture.componentRef.setInput('settings', false);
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
    return { root, save, click, fill, render };
  }

  it('previews hidden fields and saves the current configuration version', async () => {
    const { root, save, click, fill } = await screen(RegistrationSettings, 'registration-settings', rules);
    expect(root.querySelectorAll('.paper div')).toHaveLength(7);
    fill('.setting select', 'hidden');
    expect(root.querySelectorAll('.paper div')).toHaveLength(6);
    click('.primary');
    expect(save).toHaveBeenCalledWith('registration-settings', { ...rules, representative: 'hidden' }, 'PUT');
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
