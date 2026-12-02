// Shapes of the Otlob API's JSON responses and requests.

export interface Pagination<T> {
  pageIndex: number;
  pageSize: number;
  count: number;
  data: T[];
}

export interface ProductImage {
  id: number;
  url: string;
  isMain: boolean;
}

export interface Product {
  id: number;
  name: string;
  description: string;
  price: number;
  imageUrl: string;
  brandId: number;
  brand: string;
  categoryId: number;
  category: string;
  stockQuantity: number;
  inStock: boolean;
  averageRating: number;
  reviewCount: number;
  createdAt: string;
  // Updated in the background by entity update requests (may lag a few seconds behind new orders).
  soldQuantity: number;
  lastOrderedAt?: string | null;
  images: ProductImage[];
}

export interface ProductUpsert {
  name: string;
  description: string;
  price: number;
  imageUrl: string;
  brandId: number;
  categoryId: number;
  stockQuantity: number;
}

export type ProductSort = 'name' | 'priceAsc' | 'priceDesc' | 'rating' | 'newest' | 'bestSelling';

export interface ProductQuery {
  pageIndex?: number;
  pageSize?: number;
  sort?: ProductSort;
  brandId?: number;
  categoryId?: number;
  minPrice?: number;
  maxPrice?: number;
  inStock?: boolean;
  search?: string;
}

export interface NamedItem {
  id: number;
  name: string;
}

export interface Review {
  id: number;
  productId: number;
  displayName: string;
  rating: number;
  comment: string;
  createdAt: string;
  updatedAt?: string | null;
  isMine: boolean;
}

export interface BasketItem {
  productId: number;
  quantity: number;
  productName: string;
  pictureUrl: string;
  brand: string;
  category: string;
  price: number;
  stockQuantity: number;
}

export interface Basket {
  id: string;
  items: BasketItem[];
  subtotal: number;
}

export interface Address {
  firstName: string;
  lastName: string;
  street: string;
  city: string;
  country: string;
}

export interface DeliveryMethod {
  id: number;
  shortName: string;
  description: string;
  deliveryTime: string;
  cost: number;
}

export type OrderStatus = 'Pending' | 'PaymentReceived' | 'PaymentFailed' | 'Confirmed' | 'Shipped' | 'Delivered' | 'Cancelled';

export type PaymentMethod = 'CashOnDelivery' | 'Card';

export interface OrderItem {
  productId: number;
  productName: string;
  pictureUrl: string;
  price: number;
  quantity: number;
}

export interface Order {
  id: number;
  buyerEmail: string;
  orderDate: string;
  updatedAt?: string | null;
  status: OrderStatus;
  shipToAddress: Address;
  deliveryMethodId: number;
  deliveryMethod: string;
  shippingPrice: number;
  items: OrderItem[];
  subtotal: number;
  couponCode?: string | null;
  discount: number;
  total: number;
  paymentMethod: PaymentMethod;
  paidAt?: string | null;
  canCancel: boolean;
  awaitingPayment: boolean;
}

export interface CreateOrder {
  basketId: string;
  deliveryMethodId: number;
  shipToAddress: Address;
  paymentMethod: PaymentMethod;
  couponCode?: string | null;
}

export interface AdminOrderQuery {
  pageIndex?: number;
  pageSize?: number;
  status?: OrderStatus | '';
  search?: string;
}

// Returned by login, register, refresh and change-password.
export interface Session {
  email: string;
  displayName: string;
  emailConfirmed: boolean;
  roles: string[];
  token: string;
  tokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
}

export interface CurrentUser {
  email: string;
  displayName: string;
  emailConfirmed: boolean;
  roles: string[];
  // Updated in the background by entity update requests; cancelled orders don't count.
  ordersCount: number;
  totalSpent: number;
  lastOrderDate?: string | null;
}

export interface PaymentConfig {
  cardPaymentsEnabled: boolean;
  publishableKey?: string | null;
  currency: string;
}

export interface OrderPayment {
  orderId: number;
  paymentIntentId: string;
  clientSecret: string;
  amount: number;
  currency: string;
}

export interface CouponQuote {
  code: string;
  description: string;
  subtotal: number;
  discount: number;
  subtotalAfterDiscount: number;
}

export type DiscountType = 'Percentage' | 'FixedAmount';

export interface Coupon {
  id: number;
  code: string;
  description: string;
  discountType: DiscountType;
  value: number;
  minimumSubtotal?: number | null;
  startsAt?: string | null;
  expiresAt?: string | null;
  maxUses?: number | null;
  timesUsed: number;
  isActive: boolean;
}

export type CouponUpsert = Omit<Coupon, 'id' | 'timesUsed'>;

export const ORDER_STATUS_LABELS: Record<OrderStatus, string> = {
  Pending: 'Pending',
  PaymentReceived: 'Paid',
  PaymentFailed: 'Payment failed',
  Confirmed: 'Confirmed',
  Shipped: 'Shipped',
  Delivered: 'Delivered',
  Cancelled: 'Cancelled',
};
