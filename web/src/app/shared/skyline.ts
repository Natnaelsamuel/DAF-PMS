import { Component, inject, input, signal } from '@angular/core';
import { Preferences } from '../core/preferences';
import { Icon } from './icon';

@Component({
  selector: 'app-skyline',
  imports: [Icon],
  templateUrl: './skyline.html',
  styleUrl: './skyline.css',
  host: { '[class.night]': 'night()' },
})
export class Skyline {
  readonly panorama = input(false);
  protected readonly t = inject(Preferences).text;
  protected readonly night = signal(false);
  protected readonly levels = Array.from({ length: 10 }, (_, i) => i * 79);
  protected readonly city = Array.from({ length: 48 }, (_, i) => ({
    x: i * 17, y: 540 - (i * 109 % 47) - (i % 7 === 0 ? 33 : 0),
    width: 13 + i * 31 % 23,
  }));
}
