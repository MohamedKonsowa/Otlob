import { Component, computed, input } from '@angular/core';

// Read-only star rating, e.g. 4.5 out of 5.
@Component({
  selector: 'app-rating-stars',
  template: `
    <span class="stars" [attr.aria-label]="label()" role="img">
      @for (star of stars(); track $index) {
        <span class="star" [class.full]="star === 1" [class.half]="star === 0.5" aria-hidden="true">★</span>
      }
      @if (count() !== null) {
        <span class="stars-count">({{ count() }})</span>
      }
    </span>
  `,
})
export class RatingStars {
  readonly rating = input.required<number>();
  readonly count = input<number | null>(null);

  protected readonly stars = computed(() => {
    const rounded = Math.round(this.rating() * 2) / 2;
    return [1, 2, 3, 4, 5].map((i) => (rounded >= i ? 1 : rounded >= i - 0.5 ? 0.5 : 0));
  });

  protected readonly label = computed(() => `Rated ${this.rating().toFixed(1)} out of 5`);
}
