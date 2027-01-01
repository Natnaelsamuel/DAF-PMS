import { Component, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Feedback, Screen } from './common';

interface Settings {
  displayName: string; timeZone: string; defaultCurrency: string; defaultLanguage: string; version: string;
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
            <label>{{ t().name }}<input [(ngModel)]="data.displayName" maxlength="200" required /></label>
            <label>{{ t().defaultLanguage }}
              <select [(ngModel)]="data.defaultLanguage"><option value="en">{{ t().english }}</option>
                <option value="am">{{ t().amharic }}</option></select>
            </label>
            <label>{{ t().timezone }}<input [(ngModel)]="data.timeZone" maxlength="64" required /></label>
            <label>{{ t().currency }}<input [(ngModel)]="data.defaultCurrency" maxlength="3" required /></label>
          </div>
          <button class="primary" (click)="save(data)">{{ t().save }}</button>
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
  protected email = '';
  protected password = '';

  constructor() {
    super();
    if (this.page.title === 'settings') void this.run(() => this.load());
  }

  private async load() { this.model.set(await this.read<Settings>(this.path)); }

  protected save(data: Settings) {
    void this.run(async () => {
      await this.session.save(this.path, data, 'PUT');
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
