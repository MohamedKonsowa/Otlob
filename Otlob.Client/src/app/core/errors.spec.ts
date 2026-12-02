import { HttpErrorResponse } from '@angular/common/http';
import { errorMessage } from './errors';

describe('errorMessage', () => {
  it('joins validation errors', () => {
    const error = new HttpErrorResponse({ status: 400, error: { title: 'One or more validation errors occurred.', errors: { Email: ['Bad email.'], Password: ['Too short.'] } } });
    expect(errorMessage(error)).toBe('Bad email. Too short.');
  });

  it('uses the problem detail', () => {
    const error = new HttpErrorResponse({ status: 404, error: { title: 'Not found', detail: 'Order 7 was not found.' } });
    expect(errorMessage(error)).toBe('Order 7 was not found.');
  });

  it('explains network failures', () => {
    expect(errorMessage(new HttpErrorResponse({ status: 0 }))).toContain("Can't reach the server");
  });

  it('falls back for anything else', () => {
    expect(errorMessage(new Error('boom'), 'Fallback')).toBe('Fallback');
  });
});
