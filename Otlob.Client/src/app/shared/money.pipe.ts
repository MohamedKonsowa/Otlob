import { Pipe, PipeTransform } from '@angular/core';

// Prices are stored in Egyptian pounds (the API's Payments:Currency).
export const CURRENCY = 'EGP';

const formatter = new Intl.NumberFormat('en-US', { style: 'currency', currency: CURRENCY, minimumFractionDigits: 2 });

export function formatMoney(value: number | null | undefined): string {
  return formatter.format(value ?? 0);
}

@Pipe({ name: 'money' })
export class MoneyPipe implements PipeTransform {
  transform(value: number | null | undefined): string {
    return formatMoney(value);
  }
}
