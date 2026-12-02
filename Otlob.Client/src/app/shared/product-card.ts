import { Component, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { BasketService } from '../core/basket.service';
import { errorMessage } from '../core/errors';
import { Product } from '../core/models';
import { ToastService } from '../core/toast.service';
import { WishlistService } from '../core/wishlist.service';
import { MoneyPipe } from './money.pipe';
import { RatingStars } from './rating-stars';

@Component({
  selector: 'app-product-card',
  imports: [RouterLink, MoneyPipe, RatingStars],
  template: `
    @let p = product();
    <article class="card product-card">
      <a [routerLink]="['/products', p.id]" class="product-card-image">
        <img [src]="p.imageUrl" [alt]="p.name" loading="lazy" />
        @if (!p.inStock) {
          <span class="badge badge-muted product-card-flag">Out of stock</span>
        } @else if (p.stockQuantity <= 5) {
          <span class="badge badge-warn product-card-flag">Only {{ p.stockQuantity }} left</span>
        }
      </a>
      <button type="button" class="wish-button" [class.active]="wishlist.has(p.id)" (click)="toggleWishlist()"
              [attr.aria-label]="wishlist.has(p.id) ? 'Remove from wishlist' : 'Add to wishlist'" [attr.aria-pressed]="wishlist.has(p.id)">♥</button>
      <div class="product-card-body">
        <span class="eyebrow">{{ p.brand }}</span>
        <a [routerLink]="['/products', p.id]" class="product-card-name">{{ p.name }}</a>
        @if (p.reviewCount > 0) {
          <app-rating-stars [rating]="p.averageRating" [count]="p.reviewCount" />
        }
        <div class="product-card-footer">
          <strong class="price">{{ p.price | money }}</strong>
          <button type="button" class="btn btn-primary btn-sm" [disabled]="!p.inStock || adding()" (click)="addToBasket()">
            {{ adding() ? 'Adding…' : 'Add to basket' }}
          </button>
        </div>
      </div>
    </article>
  `,
})
export class ProductCard {
  readonly product = input.required<Product>();

  protected readonly wishlist = inject(WishlistService);
  private readonly basket = inject(BasketService);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly adding = signal(false);

  addToBasket(): void {
    this.adding.set(true);
    this.basket.add(this.product().id).subscribe({
      next: () => {
        this.adding.set(false);
        this.toast.success(`Added ${this.product().name} to your basket.`);
      },
      error: (error) => {
        this.adding.set(false);
        this.toast.error(errorMessage(error));
      },
    });
  }

  toggleWishlist(): void {
    if (!this.auth.isLoggedIn()) {
      void this.router.navigate(['/account/login'], { queryParams: { returnUrl: this.router.url } });
      return;
    }
    this.wishlist.toggle(this.product()).subscribe({ error: (error) => this.toast.error(errorMessage(error)) });
  }
}
