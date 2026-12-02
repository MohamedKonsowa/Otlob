import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { Basket } from './models';

const BASKET_KEY = 'otlob.basketId';

function newId(): string {
  return typeof crypto !== 'undefined' && 'randomUUID' in crypto
    ? crypto.randomUUID()
    : `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`;
}

// The basket lives on the server under an id kept in localStorage. Signing in merges it into the user's basket.
@Injectable({ providedIn: 'root' })
export class BasketService {
  private readonly http = inject(HttpClient);

  readonly basket = signal<Basket | null>(null);
  readonly itemCount = computed(() => this.basket()?.items.reduce((count, item) => count + item.quantity, 0) ?? 0);
  readonly subtotal = computed(() => this.basket()?.items.reduce((sum, item) => sum + item.price * item.quantity, 0) ?? 0);

  get id(): string {
    let id = localStorage.getItem(BASKET_KEY);
    if (!id) {
      id = newId();
      localStorage.setItem(BASKET_KEY, id);
    }
    return id;
  }

  load(): void {
    this.http.get<Basket>(`/api/basket/${this.id}`).subscribe({
      next: (basket) => this.basket.set(basket),
      // 404: the stored id belongs to another account (e.g. after signing out); start a new basket.
      error: (error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 404) this.reset();
      },
    });
  }

  quantityOf(productId: number): number {
    return this.basket()?.items.find((i) => i.productId === productId)?.quantity ?? 0;
  }

  add(productId: number, quantity = 1): Observable<Basket> {
    return this.setQuantity(productId, this.quantityOf(productId) + quantity);
  }

  setQuantity(productId: number, quantity: number): Observable<Basket> {
    const items = (this.basket()?.items ?? []).map((i) => ({ productId: i.productId, quantity: i.quantity }));
    const existing = items.find((i) => i.productId === productId);
    if (existing) existing.quantity = quantity;
    else items.push({ productId, quantity });
    return this.save(items.filter((i) => i.quantity > 0));
  }

  remove(productId: number): Observable<Basket> {
    return this.setQuantity(productId, 0);
  }

  // After signing in: fold the anonymous basket into the user's own and switch to its id.
  mergeAfterLogin(): Observable<Basket> {
    return this.http.post<Basket>('/api/basket/merge', { basketId: localStorage.getItem(BASKET_KEY) }).pipe(
      tap((basket) => {
        localStorage.setItem(BASKET_KEY, basket.id);
        this.basket.set(basket);
      }),
    );
  }

  // Starts a fresh, empty basket (after ordering or signing out).
  reset(): void {
    localStorage.removeItem(BASKET_KEY);
    this.basket.set({ id: this.id, items: [], subtotal: 0 });
  }

  private save(items: { productId: number; quantity: number }[]): Observable<Basket> {
    return this.http.post<Basket>('/api/basket', { id: this.id, items }).pipe(tap((basket) => this.basket.set(basket)));
  }
}
