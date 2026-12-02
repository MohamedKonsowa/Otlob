import { Component, inject, OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { WishlistService } from '../../core/wishlist.service';
import { ProductCard } from '../../shared/product-card';

@Component({
  selector: 'app-wishlist',
  imports: [RouterLink, ProductCard],
  template: `
    <h1>Wishlist</h1>
    @if (wishlist.items().length) {
      <div class="product-grid">
        @for (product of wishlist.items(); track product.id) {
          <app-product-card [product]="product" />
        }
      </div>
    } @else {
      <div class="empty">
        <p>Nothing saved yet. Tap ♥ on a product to keep it here.</p>
        <a routerLink="/shop" class="btn btn-primary">Browse products</a>
      </div>
    }
  `,
})
export class Wishlist implements OnInit {
  protected readonly wishlist = inject(WishlistService);

  ngOnInit(): void {
    this.wishlist.load();
  }
}
