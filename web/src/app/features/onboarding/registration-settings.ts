import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Feedback, fields, Rules, Screen, kinds, CustomField, Label } from './common';
import { Icon } from '../../shared/icon';

import { RegistrationForm } from './registration-form';

@Component({
  selector: 'app-registration-settings',
  imports: [FormsModule, Feedback, Icon, RegistrationForm],
  styleUrls: ['./screen.css', './registration-settings.css'],
  templateUrl: './registration-settings.html',
})
export class RegistrationSettings extends Screen {
  protected fields = fields;
  protected kinds = kinds;

  // Pass a new reference to the preview when the editor checks its mutable ngModel draft.
  protected preview(config: Rules): Rules { return { ...config }; }
  protected expanded = signal(false);
  protected blank = (): Label => ({ en: '', am: '' });

  protected add(rules: Rules) {
    (rules.customFields ??= []).push({
      id: crypto.randomUUID(), label: this.blank(), required: false, kind: 'text', options: [],
    });
  }

  protected changeKind(field: CustomField) {
    field.options = field.kind === 'select' ? [this.blank(), this.blank()] : [];
  }

  protected move(config: Rules, index: number, step: number) {
    const list = config.customFields!;
    list.splice(index + step, 0, ...list.splice(index, 1));
  }

  protected valid(config: Rules) {
    const distinct = (labels: Label[]) => (['en','am'] as const).every(lang => {
      const values = labels.map(label => label[lang].trim().toLowerCase());
      return !values.includes('') && new Set(values).size === values.length;
    });
    const items = config.customFields ?? [];
    return distinct(items.map(item => item.label)) &&
      items.every(item => item.kind !== 'select' || distinct(item.options));
  }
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
