import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Feedback, fields, Rules, Screen } from './common';
import { Icon } from '../../shared/icon';

@Component({
  selector: 'app-registration-settings',
  imports: [FormsModule, Feedback, Icon],
  styleUrls: ['./screen.css', './registration-settings.css'],
  template: `
    <p>{{ t().fixedHint }}</p>
    <app-feedback [screen]="this" />
    @if (rules(); as config) {
      <div class="split">
        <fieldset class="panel" [disabled]="busy()">
          <h2>{{ t().editableFields }}</h2>
          @for (key of fields; track key) {
            <label class="setting">
              {{ t()[key] }}
              <select [(ngModel)]="config[key]" [attr.aria-label]="t()[key]">
                <option value="required">{{ t().fieldRequired }}</option>
                <option value="optional">{{ t().optional }}</option>
                <option value="hidden">{{ t().hidden }}</option>
              </select>
            </label>
          }
          <button class="primary" (click)="save(config)">{{ t().save }}<app-icon name="arrow" /></button>
        </fieldset>
        <div class="panel preview">
          <h2><app-icon name="review" />{{ t().preview }}</h2>
          <div class="paper">
            @for (key of fixed; track key) { <div>{{ t()[key] }} <b>*</b></div> }
            @for (key of fields; track key) {
              @if (config[key] !== 'hidden') {
                <div>{{ t()[key] }} @if (config[key] === 'required') { <b>*</b> }</div>
              }
            }
            <small>* {{ t().fieldRequired }}</small>
          </div>
        </div>
      </div>
    }`,
})
export class RegistrationSettings extends Screen {
  protected fields = fields;
  protected fixed = ['legalName','tin','email'] as const;
  protected rules = signal<Rules | null>(null);

  constructor() {
    super();
    void this.run(() => this.load());
  }

  private async load() { this.rules.set(await this.read<Rules>(this.path)); }

  protected save(config: Rules) {
    void this.run(async () => {
      await this.session.save(this.path, config, 'PUT');
      await this.load();
    }, 'saved');
  }
}
