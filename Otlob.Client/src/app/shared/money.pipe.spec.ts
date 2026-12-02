import { MoneyPipe } from './money.pipe';

describe('MoneyPipe', () => {
  const pipe = new MoneyPipe();
  // Intl puts a non-breaking space after the currency code.
  const format = (value: number | null) => pipe.transform(value).replace(/\s/g, ' ');

  it('formats Egyptian pounds with two decimals', () => {
    expect(format(12999)).toBe('EGP 12,999.00');
    expect(format(0.5)).toBe('EGP 0.50');
  });

  it('treats missing values as zero', () => {
    expect(format(null)).toBe('EGP 0.00');
  });
});
