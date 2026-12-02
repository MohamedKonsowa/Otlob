import { Routes } from '@angular/router';
import { adminGuard, authGuard, guestGuard } from './core/guards';

// Pages are lazy-loaded so the first download stays small.
export const routes: Routes = [
  { path: '', title: 'Otlob', loadComponent: () => import('./pages/home/home').then((m) => m.Home) },
  { path: 'shop', title: 'Shop · Otlob', loadComponent: () => import('./pages/shop/shop').then((m) => m.Shop) },
  { path: 'products/:id', title: 'Product · Otlob', loadComponent: () => import('./pages/product/product-detail').then((m) => m.ProductDetail) },
  { path: 'basket', title: 'Basket · Otlob', loadComponent: () => import('./pages/basket/basket-page').then((m) => m.BasketPage) },
  { path: 'checkout', title: 'Checkout · Otlob', canActivate: [authGuard], loadComponent: () => import('./pages/checkout/checkout').then((m) => m.Checkout) },
  { path: 'orders', title: 'My orders · Otlob', canActivate: [authGuard], loadComponent: () => import('./pages/orders/orders').then((m) => m.Orders) },
  { path: 'orders/:id', title: 'Order · Otlob', canActivate: [authGuard], loadComponent: () => import('./pages/orders/order-detail').then((m) => m.OrderDetail) },
  { path: 'orders/:id/pay', title: 'Pay · Otlob', canActivate: [authGuard], loadComponent: () => import('./pages/checkout/pay').then((m) => m.Pay) },
  { path: 'wishlist', title: 'Wishlist · Otlob', canActivate: [authGuard], loadComponent: () => import('./pages/wishlist/wishlist').then((m) => m.Wishlist) },
  {
    path: 'account',
    children: [
      { path: '', title: 'Account · Otlob', canActivate: [authGuard], loadComponent: () => import('./pages/account/profile').then((m) => m.Profile) },
      { path: 'login', title: 'Sign in · Otlob', canActivate: [guestGuard], loadComponent: () => import('./pages/account/login').then((m) => m.Login) },
      { path: 'register', title: 'Register · Otlob', canActivate: [guestGuard], loadComponent: () => import('./pages/account/register').then((m) => m.Register) },
      { path: 'forgot-password', title: 'Forgot password · Otlob', loadComponent: () => import('./pages/account/forgot-password').then((m) => m.ForgotPassword) },
      { path: 'reset-password', title: 'Reset password · Otlob', loadComponent: () => import('./pages/account/reset-password').then((m) => m.ResetPassword) },
      { path: 'confirm-email', title: 'Confirm email · Otlob', loadComponent: () => import('./pages/account/confirm-email').then((m) => m.ConfirmEmail) },
    ],
  },
  {
    path: 'admin',
    canActivate: [adminGuard],
    loadComponent: () => import('./pages/admin/admin-layout').then((m) => m.AdminLayout),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'orders' },
      { path: 'orders', title: 'Orders · Admin', loadComponent: () => import('./pages/admin/admin-orders').then((m) => m.AdminOrders) },
      { path: 'products', title: 'Products · Admin', loadComponent: () => import('./pages/admin/admin-products').then((m) => m.AdminProducts) },
      { path: 'products/:id', title: 'Edit product · Admin', loadComponent: () => import('./pages/admin/admin-product-edit').then((m) => m.AdminProductEdit) },
      { path: 'catalog', title: 'Brands & categories · Admin', loadComponent: () => import('./pages/admin/admin-catalog').then((m) => m.AdminCatalog) },
      { path: 'coupons', title: 'Coupons · Admin', loadComponent: () => import('./pages/admin/admin-coupons').then((m) => m.AdminCoupons) },
    ],
  },
  { path: '**', title: 'Not found · Otlob', loadComponent: () => import('./pages/not-found').then((m) => m.NotFound) },
];
