import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { Product } from './models';

@Injectable({ providedIn: 'root' })
export class WishlistService {
  private readonly http = inject(HttpClient);

  readonly items = signal<Product[]>([]);
  readonly ids = computed(() => new Set(this.items().map((p) => p.id)));

  load(): void {
    this.http.get<Product[]>('/api/wishlist').subscribe({ next: (items) => this.items.set(items), error: () => undefined });
  }

  has(productId: number): boolean {
    return this.ids().has(productId);
  }

  toggle(product: Product): Observable<void> {
    return this.has(product.id)
      ? this.http.delete<void>(`/api/wishlist/${product.id}`).pipe(tap(() => this.items.update((items) => items.filter((p) => p.id !== product.id))))
      : this.http.put<void>(`/api/wishlist/${product.id}`, {}).pipe(tap(() => this.items.update((items) => [product, ...items])));
  }

  clear(): void {
    this.items.set([]);
  }
}
