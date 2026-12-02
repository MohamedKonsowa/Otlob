import { Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CatalogService } from '../../core/catalog.service';
import { NamedItem, Product } from '../../core/models';
import { ProductCard } from '../../shared/product-card';

@Component({
  selector: 'app-home',
  imports: [RouterLink, ProductCard],
  template: `
    <section class="hero">
      <div>
        <p class="eyebrow">Everything you need, delivered</p>
        <h1>Shop electronics, fashion, home and outdoor gear in one place.</h1>
        <p class="muted">Pay by card or cash on delivery. Use <strong>WELCOME10</strong> for 10% off.</p>
        <a routerLink="/shop" class="btn btn-primary btn-lg">Start shopping</a>
      </div>
    </section>

    @if (categories().length) {
      <section class="section">
        <h2>Shop by category</h2>
        <div class="category-tiles">
          @for (category of categories(); track category.id) {
            <a class="card category-tile" [routerLink]="['/shop']" [queryParams]="{ categoryId: category.id }">{{ category.name }}</a>
          }
        </div>
      </section>
    }

    <section class="section">
      <div class="section-head">
        <h2>New arrivals</h2>
        <a routerLink="/shop" [queryParams]="{ sort: 'newest' }">See all</a>
      </div>
      <div class="product-grid">
        @for (product of newest(); track product.id) {
          <app-product-card [product]="product" />
        }
      </div>
    </section>

    @if (topRated().length) {
      <section class="section">
        <div class="section-head">
          <h2>Top rated</h2>
          <a routerLink="/shop" [queryParams]="{ sort: 'rating' }">See all</a>
        </div>
        <div class="product-grid">
          @for (product of topRated(); track product.id) {
            <app-product-card [product]="product" />
          }
        </div>
      </section>
    }
  `,
})
export class Home implements OnInit {
  private readonly catalog = inject(CatalogService);
  protected readonly categories = signal<NamedItem[]>([]);
  protected readonly newest = signal<Product[]>([]);
  protected readonly topRated = signal<Product[]>([]);

  ngOnInit(): void {
    this.catalog.getCategories().subscribe((c) => this.categories.set(c));
    this.catalog.getProducts({ sort: 'newest', pageSize: 4, inStock: true }).subscribe((p) => this.newest.set(p.data));
    this.catalog.getProducts({ sort: 'rating', pageSize: 4 }).subscribe((p) => this.topRated.set(p.data.filter((x) => x.reviewCount > 0)));
  }
}
