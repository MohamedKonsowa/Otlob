import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import { CouponQuote, CreateOrder, DeliveryMethod, Order, OrderPayment, PaymentConfig } from './models';

@Injectable({ providedIn: 'root' })
export class OrderService {
  private readonly http = inject(HttpClient);
  private paymentConfig$?: Observable<PaymentConfig>;

  getDeliveryMethods(): Observable<DeliveryMethod[]> {
    return this.http.get<DeliveryMethod[]>('/api/orders/delivery-methods');
  }

  createOrder(order: CreateOrder): Observable<Order> {
    return this.http.post<Order>('/api/orders', order);
  }

  getOrders(): Observable<Order[]> {
    return this.http.get<Order[]>('/api/orders');
  }

  getOrder(id: number): Observable<Order> {
    return this.http.get<Order>(`/api/orders/${id}`);
  }

  cancelOrder(id: number): Observable<Order> {
    return this.http.post<Order>(`/api/orders/${id}/cancel`, {});
  }

  getPaymentConfig(): Observable<PaymentConfig> {
    return (this.paymentConfig$ ??= this.http.get<PaymentConfig>('/api/payments/config').pipe(shareReplay(1)));
  }

  startPayment(orderId: number): Observable<OrderPayment> {
    return this.http.post<OrderPayment>(`/api/payments/${orderId}`, {});
  }

  quoteCoupon(code: string, basketId: string): Observable<CouponQuote> {
    return this.http.post<CouponQuote>('/api/coupons/quote', { code, basketId });
  }
}
