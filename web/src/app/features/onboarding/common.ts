import { Component, inject, input, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { Session, errorKey } from '../../core/session';
import { Preferences } from '../../core/preferences';
import { Key } from '../../core/messages';
import { Page } from '../../core/pages';

export const fields = ['representative', 'phone', 'address', 'license', 'website'] as const;
export type FieldName = typeof fields[number];
export interface Label { en: string; am: string }
export const kinds = ['text', 'multiline', 'email', 'number', 'date', 'select'] as const;
export interface CustomField {
  id: string; label: Label; kind: 'text' | 'multiline' | 'email' | 'number' | 'date' | 'select'; required: boolean; options: Label[];
}
export interface Answer { id: string; label: Label; kind: CustomField['kind']; value: string; choice?: Label }
export type Rules = Record<FieldName, 'optional' | 'required' | 'hidden'> & { version: string; customFields?: CustomField[] };
export interface Plan {
  id: string; name: string; price: number; currency: string; maxUsers: number;
  termDays: number; available: boolean; version: string;
}

export abstract class Screen {
  protected session = inject(Session);
  protected p = inject(Preferences);
  protected t = this.p.text;
  protected page: Page = inject(ActivatedRoute).snapshot.data['page'];
  protected path = this.page.path;
  readonly busy = signal(false);
  readonly error = signal<Key | null>(null);
  readonly notice = signal<Key | null>(null);
  protected number = signal(1);
  protected plans = signal<Plan[]>([]);
  protected planPage = signal(1);
  protected planId = '';

  protected read<T>(path: string) { return this.session.get<T>('/api/v1/' + path); }

  protected async run(action: () => Promise<void>, message?: Key) {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);
    try {
      await action();
      this.notice.set(message ?? null);
    } catch (e) {
      this.error.set(errorKey(e));
    } finally {
      this.busy.set(false);
    }
  }

  protected async choices(page = 1) {
    this.planId = '';
    this.plans.set(await this.read<Plan[]>(this.path + '/plans?page=' + page));
    this.planPage.set(page);
  }

  protected movePlans(page: number) { return this.run(() => this.choices(page)); }

  protected price(plan: Plan) {
    return new Intl.NumberFormat(this.p.language(), { style: 'currency', currency: plan.currency,
      currencyDisplay: 'code' }).format(plan.price);
  }
}

@Component({
  selector: 'app-feedback',
  template: `@if (screen().error(); as key) { <p role="alert">{{ t()[key] }}</p> }
    @else if (screen().notice(); as key) { <p role="status">{{ t()[key] }}</p> }
    @else if (screen().busy()) { <p role="status">{{ t().loading }}</p> }`,
})
export class Feedback {
  protected t = inject(Preferences).text;
  readonly screen = input.required<Screen>();
}
