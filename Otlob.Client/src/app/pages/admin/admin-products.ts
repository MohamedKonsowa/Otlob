import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AdminService } from '../../core/admin.service';
import { CatalogService } from '../../core/catalog.service';
import { errorMessage } from '../../core/errors';
import { Pagination, Product } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { MoneyPipe } from '../../shared/money.pipe';
import { Pager } from '../../shared/pager';

@Component({
  selector: 'app-admin-products',
  imports: [FormsModule, RouterLink, MoneyPipe, Pager],
  template: `
    <div class="toolbar">
      <form (ngSubmit)="load(1)" class="toolbar-group">
        <input type="search" name="search" [(ngModel)]="search" placeholder="Search products" aria-label="Search products" />
        <button type="submit" class="btn btn-ghost btn-sm">Search</button>
      </form>
      <a routerLink="new" class="btn btn-primary btn-sm">New product</a>
    </div>

    @if (page(); as p) {
      <div class="card table-wrap">
        <table class="table">
          <thead>
            <tr><th></th><th>Name</th><th>Brand / category</th><th>Price</th><th>Stock</th><th>Sold</th><th>Rating</th><th></th></tr>
          </thead>
          <tbody>
            @for (product of p.data; track product.id) {
              <tr>
                <td><img class="thumb-sm" [src]="product.imageUrl" [alt]="product.name" /></td>
                <td><a [routerLink]="[product.id]">{{ product.name }}</a></td>
                <td class="muted">{{ product.brand }} · {{ product.category }}</td>
                <td>{{ product.price | money }}</td>
                <td [class.warn]="product.stockQuantity <= 5">{{ product.stockQuantity }}</td>
                <td>{{ product.soldQuantity }}</td>
                <td>{{ product.reviewCount ? product.averageRating.toFixed(1) + ' (' + product.reviewCount + ')' : '—' }}</td>
                <td class="actions">
                  <a [routerLink]="[product.id]" class="btn btn-ghost btn-sm">Edit</a>
                  <button type="button" class="btn btn-danger btn-sm" (click)="remove(product)">Delete</button>
                </td>
              </tr>
            } @empty {
              <tr><td colspan="8" class="muted">No products found.</td></tr>
            }
          </tbody>
        </table>
      </div>
      <app-pager [pageIndex]="p.pageIndex" [pageSize]="p.pageSize" [count]="p.count" (pageChange)="load($event)" />
    } @else {
      <p class="muted">Loading…</p>
    }
  `,
})
export class AdminProducts implements OnInit {
  private readonly catalog = inject(CatalogService);
  private readonly admin = inject(AdminService);
  private readonly toast = inject(ToastService);
  protected search = '';
  protected readonly page = signal<Pagination<Product> | null>(null);
  private pageIndex = 1;

  ngOnInit(): void {
    this.load(1);
  }

  load(pageIndex: number): void {
    this.pageIndex = pageIndex;
    this.catalog.getProducts({ pageIndex, pageSize: 20, search: this.search.trim() || undefined, sort: 'name' }).subscribe({
      next: (page) => this.page.set(page),
      error: (error) => this.toast.error(errorMessage(error)),
    });
  }

  remove(product: Product): void {
    if (!confirm(`Delete "${product.name}"? Past orders keep their copy.`)) return;
    this.admin.deleteProduct(product.id).subscribe({
      next: () => {
        this.toast.success(`Deleted ${product.name}.`);
        this.load(this.pageIndex);
      },
      error: (error) => this.toast.error(errorMessage(error)),
    });
  }
}
