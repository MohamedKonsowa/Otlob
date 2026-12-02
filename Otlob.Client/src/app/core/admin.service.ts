import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { toParams } from './catalog.service';
import { AdminOrderQuery, Coupon, CouponUpsert, NamedItem, Order, OrderStatus, Pagination, Product, ProductUpsert } from './models';

@Injectable({ providedIn: 'root' })
export class AdminService {
  private readonly http = inject(HttpClient);

  // Products
  createProduct(product: ProductUpsert): Observable<Product> {
    return this.http.post<Product>('/api/products', product);
  }

  updateProduct(id: number, product: ProductUpsert): Observable<Product> {
    return this.http.put<Product>(`/api/products/${id}`, product);
  }

  deleteProduct(id: number): Observable<void> {
    return this.http.delete<void>(`/api/products/${id}`);
  }

  uploadImage(productId: number, file: File, setAsMain: boolean): Observable<Product> {
    const form = new FormData();
    form.append('file', file);
    return this.http.post<Product>(`/api/products/${productId}/images`, form, { params: new HttpParams().set('setAsMain', setAsMain) });
  }

  setMainImage(productId: number, imageId: number): Observable<Product> {
    return this.http.put<Product>(`/api/products/${productId}/images/${imageId}/main`, {});
  }

  deleteImage(productId: number, imageId: number): Observable<Product> {
    return this.http.delete<Product>(`/api/products/${productId}/images/${imageId}`);
  }

  deleteReview(productId: number, reviewId: number): Observable<void> {
    return this.http.delete<void>(`/api/products/${productId}/reviews/${reviewId}`);
  }

  // Brands and categories ("brands" or "categories")
  createLookup(kind: 'brands' | 'categories', name: string): Observable<NamedItem> {
    return this.http.post<NamedItem>(`/api/${kind}`, { name });
  }

  renameLookup(kind: 'brands' | 'categories', id: number, name: string): Observable<NamedItem> {
    return this.http.put<NamedItem>(`/api/${kind}/${id}`, { name });
  }

  deleteLookup(kind: 'brands' | 'categories', id: number): Observable<void> {
    return this.http.delete<void>(`/api/${kind}/${id}`);
  }

  // Orders
  getOrders(query: AdminOrderQuery): Observable<Pagination<Order>> {
    return this.http.get<Pagination<Order>>('/api/admin/orders', { params: toParams(query) });
  }

  setOrderStatus(id: number, status: OrderStatus): Observable<Order> {
    return this.http.put<Order>(`/api/admin/orders/${id}/status`, { status });
  }

  // Coupons
  getCoupons(): Observable<Coupon[]> {
    return this.http.get<Coupon[]>('/api/admin/coupons');
  }

  createCoupon(coupon: CouponUpsert): Observable<Coupon> {
    return this.http.post<Coupon>('/api/admin/coupons', coupon);
  }

  updateCoupon(id: number, coupon: CouponUpsert): Observable<Coupon> {
    return this.http.put<Coupon>(`/api/admin/coupons/${id}`, coupon);
  }

  deleteCoupon(id: number): Observable<void> {
    return this.http.delete<void>(`/api/admin/coupons/${id}`);
  }
}
