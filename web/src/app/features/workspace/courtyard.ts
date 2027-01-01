import { Component, inject, signal } from '@angular/core';
import { Preferences } from '../../core/preferences';
import { Icon } from '../../shared/icon';

@Component({
  selector: 'app-courtyard',
  imports: [Icon],
  templateUrl: './courtyard.html',
  styleUrl: './courtyard.css',
  host: { '[class.night]': 'night()', '[class.rain]': 'rain()' },
})
export class Courtyard {
  protected readonly t = inject(Preferences).text;
  protected readonly night = signal(false);
  protected readonly rain = signal(false);
  protected readonly blocks = Array.from({ length: 52 }, (_, i) => ({
    x: i * 24, y: 181 - (i * 37 % 46), width: 17 + i * 27 % 21,
  }));
  protected readonly floors = [0, 43, 86, 129, 172];
  protected readonly bays = [0, 80, 160];
  protected readonly trees = [28, 154, 308, 592, 849, 959, 1110, 1195];
  protected readonly ripples = [310, 590, 712, 422, 892, 1008];
}
