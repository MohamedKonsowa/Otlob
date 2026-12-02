import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, map, Observable, of } from 'rxjs';
import { AuthService } from './auth.service';
import { BasketService } from './basket.service';
import { WishlistService } from './wishlist.service';

// What happens around signing in and out, beyond the tokens themselves.
@Injectable({ providedIn: 'root' })
export class AccountFlowService {
  private readonly auth = inject(AuthService);
  private readonly basket = inject(BasketService);
  private readonly wishlist = inject(WishlistService);
  private readonly router = inject(Router);

  // Moves the anonymous basket into the user's basket and loads their wishlist.
  afterSignIn(): Observable<void> {
    this.wishlist.load();
    return this.basket.mergeAfterLogin().pipe(
      map(() => undefined),
      catchError(() => of(undefined)),
    );
  }

  signOut(): void {
    this.auth.logout();
    this.basket.reset();
    this.wishlist.clear();
    void this.router.navigateByUrl('/');
  }
}
