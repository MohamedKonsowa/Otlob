import { HttpErrorResponse } from '@angular/common/http';

// Turns an API error (RFC 7807 problem details, or validation errors) into one readable sentence.
export function errorMessage(error: unknown, fallback = 'Something went wrong. Please try again.'): string {
  if (error instanceof HttpErrorResponse) {
    const body = error.error;
    if (body && typeof body === 'object') {
      const errors = (body as { errors?: Record<string, string[] | string> }).errors;
      if (errors && typeof errors === 'object') {
        const messages = Object.values(errors).flat().filter((m): m is string => typeof m === 'string' && m.length > 0);
        if (messages.length) return messages.join(' ');
      }
      const detail = (body as { detail?: unknown }).detail;
      if (typeof detail === 'string' && detail) return detail;
      const title = (body as { title?: unknown }).title;
      if (typeof title === 'string' && title) return title;
    }
    if (error.status === 0) return "Can't reach the server. Check your connection and try again.";
  }
  return fallback;
}
