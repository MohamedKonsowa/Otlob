import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-admin-layout',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="page-head">
      <h1>Admin</h1>
    </div>
    <nav class="tabs" aria-label="Admin sections">
      <a routerLink="orders" routerLinkActive="active">Orders</a>
      <a routerLink="products" routerLinkActive="active">Products</a>
      <a routerLink="catalog" routerLinkActive="active">Brands &amp; categories</a>
      <a routerLink="coupons" routerLinkActive="active">Coupons</a>
    </nav>
    <router-outlet />
  `,
})
export class AdminLayout {}
