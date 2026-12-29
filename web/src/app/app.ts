import { Component, DOCUMENT, computed, effect, inject, signal } from '@angular/core';
import { messages, type Language } from './core/messages';

@Component({
  selector: 'app-root',
  standalone: true,
  templateUrl: './app.html',
})
export class App {
  private readonly document = inject(DOCUMENT);
  protected readonly language = signal<Language>('en');
  protected readonly text = computed(() => messages[this.language()]);
  protected readonly alternate = computed(() => this.language() === 'en' ? 'am' : 'en');

  constructor() {
    effect(() => {
      this.document.documentElement.lang = this.language();
      this.document.title = this.text().brand + ' · ' + this.text().title;
    });
  }
}
