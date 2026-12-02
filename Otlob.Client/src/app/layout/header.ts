import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { filter } from 'rxjs';
import { AccountFlowService } from '../core/account-flow.service';
import { AuthService } from '../core/auth.service';
import { BasketService } from '../core/basket.service';
import { WishlistService } from '../core/wishlist.service';

@Component({
  selector: 'app-header',
  imports: [RouterLink, RouterLinkActive, FormsModule],
  template: `
    <header class="site-header">
      <div class="container header-row">
        <a routerLink="/" class="logo" aria-label="Otlob home">otlob<span>.</span></a>

        <form class="header-search" role="search" (ngSubmit)="search()">
          <input type="search" name="q" [(ngModel)]="query" placeholder="Search products" aria-label="Search products" />
          <button type="submit" class="btn btn-primary btn-sm">Search</button>
        </form>

        <nav class="header-nav" aria-label="Main">
          <a routerLink="/shop" routerLinkActive="active">Shop</a>
          @if (auth.isLoggedIn()) {
            <a routerLink="/wishlist" routerLinkActive="active" class="icon-link" aria-label="Wishlist">
              ♥ <span class="sr-only">Wishlist</span>
              @if (wishlist.items().length) {
                <span class="count">{{ wishlist.items().length }}</span>
              }
            </a>
          }
          <a routerLink="/basket" routerLinkActive="active" class="icon-link basket-link" aria-label="Basket">
            🛒 <span class="sr-only">Basket</span>
            @if (basket.itemCount()) {
              <span class="count">{{ basket.itemCount() }}</span>
            }
          </a>

          @if (auth.user(); as user) {
            <div class="menu">
              <button type="button" class="btn btn-ghost btn-sm" (click)="menuOpen.set(!menuOpen())" [attr.aria-expanded]="menuOpen()">
                {{ user.displayName }} ▾
              </button>
              @if (menuOpen()) {
                <div class="menu-panel" role="menu">
                  <a routerLink="/orders" role="menuitem">My orders</a>
                  <a routerLink="/wishlist" role="menuitem">Wishlist</a>
                  <a routerLink="/account" role="menuitem">Account</a>
                  @if (auth.isAdmin()) {
                    <a routerLink="/admin" role="menuitem">Admin</a>
                  }
                  <button type="button" role="menuitem" (click)="signOut()">Sign out</button>
                </div>
              }
            </div>
          } @else {
            <a routerLink="/account/login" class="btn btn-ghost btn-sm">Sign in</a>
            <a routerLink="/account/register" class="btn btn-primary btn-sm">Register</a>
          }
        </nav>
      </div>
    </header>
  `,
})
export class Header {
  protected readonly auth = inject(AuthService);
  protected readonly basket = inject(BasketService);
  protected readonly wishlist = inject(WishlistService);
  private readonly accountFlow = inject(AccountFlowService);
  private readonly router = inject(Router);

  protected query = '';
  protected readonly menuOpen = signal(false);

  constructor() {
    this.router.events.pipe(filter((e) => e instanceof NavigationEnd)).subscribe(() => this.menuOpen.set(false));
  }

  search(): void {
    void this.router.navigate(['/shop'], { queryParams: { search: this.query.trim() || null } });
  }

  signOut(): void {
    this.menuOpen.set(false);
    this.accountFlow.signOut();
  }
}
