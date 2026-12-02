import { Component, inject, OnInit } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';
import { BasketService } from './core/basket.service';
import { WishlistService } from './core/wishlist.service';
import { Header } from './layout/header';
import { Toasts } from './shared/toasts';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, Header, Toasts],
  template: `
    <a class="skip-link" href="#main">Skip to content</a>
    <app-header />
    <main id="main" class="container page">
      <router-outlet />
    </main>
    <footer class="site-footer">
      <div class="container footer-row">
        <span>© {{ year }} Otlob</span>
        <nav aria-label="Footer">
          <a routerLink="/shop">Shop</a>
          <a routerLink="/orders">Orders</a>
          <a routerLink="/account">Account</a>
        </nav>
      </div>
    </footer>
    <app-toasts />
  `,
})
export class App implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly basket = inject(BasketService);
  private readonly wishlist = inject(WishlistService);
  protected readonly year = new Date().getFullYear();

  ngOnInit(): void {
    this.basket.load();
    if (this.auth.isLoggedIn()) this.wishlist.load();
  }
}
