import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import { NamedItem, Pagination, Product, ProductQuery, Review } from './models';

export function toParams(query: object): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== null && value !== '') params = params.set(key, String(value));
  }
  return params;
}

@Injectable({ providedIn: 'root' })
export class CatalogService {
  private readonly http = inject(HttpClient);
  private brands$?: Observable<NamedItem[]>;
  private categories$?: Observable<NamedItem[]>;

  getProducts(query: ProductQuery): Observable<Pagination<Product>> {
    return this.http.get<Pagination<Product>>('/api/products', { params: toParams(query) });
  }

  getProduct(id: number): Observable<Product> {
    return this.http.get<Product>(`/api/products/${id}`);
  }

  // Cached for the session; call refreshLookups() after an admin changes them.
  getBrands(): Observable<NamedItem[]> {
    return (this.brands$ ??= this.http.get<NamedItem[]>('/api/brands').pipe(shareReplay(1)));
  }

  getCategories(): Observable<NamedItem[]> {
    return (this.categories$ ??= this.http.get<NamedItem[]>('/api/categories').pipe(shareReplay(1)));
  }

  refreshLookups(): void {
    this.brands$ = undefined;
    this.categories$ = undefined;
  }

  getReviews(productId: number, pageIndex = 1, pageSize = 5): Observable<Pagination<Review>> {
    return this.http.get<Pagination<Review>>(`/api/products/${productId}/reviews`, { params: toParams({ pageIndex, pageSize }) });
  }

  saveReview(productId: number, rating: number, comment: string): Observable<Review> {
    return this.http.post<Review>(`/api/products/${productId}/reviews`, { rating, comment });
  }

  deleteMyReview(productId: number): Observable<void> {
    return this.http.delete<void>(`/api/products/${productId}/reviews/mine`);
  }
}
