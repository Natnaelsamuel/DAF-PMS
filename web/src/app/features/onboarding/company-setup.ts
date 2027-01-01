import { Component, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Feedback, Screen } from './common';

interface Settings {
  displayName: string; legalName: string; organizationVersion: string; timeZone: string; defaultCurrency: string; defaultLanguage: string; version: string;
}

@Component({
  selector: 'app-company-setup',
  imports: [FormsModule, Feedback],
  styleUrl: './screen.css',
  template: `
    <app-feedback [screen]="this" />
    <fieldset class="panel" [disabled]="busy()">
      @if (settings()) {
        @if (model(); as data) {
          <div class="fields">
            <label>{{ t().legalName }}<input [(ngModel)]="data.displayName" maxlength="200" required /></label>
            <label>{{ t().defaultLanguage }}
              <select [(ngModel)]="data.defaultLanguage"><option value="en">{{ t().english }}</option>
                <option value="am">{{ t().amharic }}</option></select>
            </label>
            <label>{{ t().timezone }}<input [(ngModel)]="data.timeZone" maxlength="64" required /></label>
            <label>{{ t().currency }}<input [(ngModel)]="data.defaultCurrency" maxlength="3" required /></label>
          </div>
          @if (previous() && previous() !== data.displayName) {
            <p><button class="link" (click)="data.displayName = previous()">{{ t().usePrevious }} · {{ previous() }}</button></p>
          }
          <div class="actions"><button class="primary" [disabled]="!data.displayName.trim()" (click)="save(data)">{{ t().save }}</button></div>
        }
      } @else {
        <h2>{{ t().invite }}</h2><p class="muted">{{ t().inviteHint }}</p>
        <div class="fields">
          <label>{{ t().email }}<input type="email" [(ngModel)]="email" autocomplete="off" required /></label>
          <label>{{ t().temporary }}<input type="password" [(ngModel)]="password" autocomplete="new-password" /></label>
        </div>
        <small>{{ t().rules }}</small>
        <div class="actions"><button class="primary" [disabled]="!email.trim()" (click)="invite()">{{ t().invite }}</button></div>
      }
    </fieldset>`,
})
export class CompanySetup extends Screen {
  readonly settings = input.required<boolean>();
  readonly saved = output<void>();
  protected model = signal<Settings | null>(null);
  protected previous = signal('');
  protected email = '';
  protected password = '';

  constructor() {
    super();
    if (this.page.title === 'settings') void this.run(() => this.load());
  }

  private async load() {
    const data = await this.read<Settings>(this.path);
    this.previous.set(data.displayName !== data.legalName ? data.displayName : '');
    this.model.set({ ...data, displayName: data.legalName });
  }

  protected save(data: Settings) {
    void this.run(async () => {
      const { displayName, defaultLanguage, defaultCurrency, timeZone, version, organizationVersion } = data;
      await this.session.save(this.path, { displayName, defaultLanguage, defaultCurrency, timeZone, version, organizationVersion }, 'PUT');
      await this.session.companies(1);
      await this.load();
    }, 'saved');
  }

  protected invite() {
    void this.run(async () => {
      try {
        await this.session.save('users', { email: this.email.trim(), temporaryPassword: this.password || null });
        this.email = '';
        this.saved.emit();
      } finally {
        this.password = '';
      }
    }, 'saved');
  }
}
