import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';

describe('App', () => {
  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
  });

  it('renders the header and loads the basket', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const http = TestBed.inject(HttpTestingController);
    http.expectOne((req) => req.url.startsWith('/api/basket/')).flush({ id: 'b1', items: [{ productId: 1, quantity: 2 }], subtotal: 0 });
    await fixture.whenStable();

    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('.logo')?.textContent).toContain('otlob');
    expect(element.querySelector('.basket-link .count')?.textContent?.trim()).toBe('2');
    expect(element.textContent).toContain('Sign in');
  });
});
