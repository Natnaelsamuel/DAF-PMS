import { DOCUMENT, Injectable, computed, effect, inject, signal } from '@angular/core';
import { Language, messages } from './messages';

@Injectable({ providedIn: 'root' })
export class Preferences {
  private readonly document = inject(DOCUMENT);
  readonly language = signal<Language>(this.read('language') === 'am' ? 'am' : 'en');
  readonly calendar = signal(this.read('calendar') === 'ethiopic' ? 'ethiopic' : 'gregory');
  readonly text = computed(() => messages[this.language()]);

  constructor() {
    effect(() => {
      this.document.documentElement.lang = this.language();
      this.document.title = this.text().brand + ' · ' + this.text().product;
      try {
        localStorage.setItem('language', this.language());
        localStorage.setItem('calendar', this.calendar());
      } catch {
        // Storage may be disabled. Preferences still apply for this visit.
        return;
      }
    });
  }

  private read(key: string) {
    try { return localStorage.getItem(key); }
    catch { return null; }
  }

  private formatter(withTime: boolean) {
    return computed(() => new Intl.DateTimeFormat(this.language(), {
      calendar: this.calendar(), timeZone: 'Africa/Addis_Ababa',
      dateStyle: 'medium', timeStyle: withTime ? 'short' : undefined,
    }));
  }

  private readonly dateOnly = this.formatter(false);
  private readonly timestamp = this.formatter(true);

  date(value: string | Date, withTime = false) {
    const formatter = withTime ? this.timestamp() : this.dateOnly();
    const date = new Date(value);
    if (this.calendar() !== 'ethiopic') return formatter.format(date);
    // The default Latin era abbreviation can be mistaken for a time of day.
    return formatter.formatToParts(date)
      .map(part => part.type === 'era' ? this.text().ethiopianEra : part.value).join('');
  }
}
