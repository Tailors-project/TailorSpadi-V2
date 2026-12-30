import { expect, it } from 'vitest';
import { configureTimeZone, formatBusinessTime, formatCalendarDate, formatMoney } from './regional';

it('uses the platform day while preserving calendar dates and currency', () => {
  try {
    configureTimeZone('UTC');
    expect(formatBusinessTime('2026-12-31T23:30:00Z')).toContain('2026');
    configureTimeZone('Africa/Lagos');
    expect(formatBusinessTime('2026-12-31T23:30:00Z')).toContain('2027');
    expect(formatCalendarDate('2026-12-31')).toBe('2026-12-31');
    expect(formatMoney(15000)).toBe('₦15,000.00');
    expect(formatMoney(15, 'USD')).not.toContain('₦');
  } finally {
    configureTimeZone('Africa/Lagos');
  }
});
