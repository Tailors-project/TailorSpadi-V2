import { describe, expect, it } from 'vitest';
import { convertLength, lengthValue, measurementDue } from './measurements';

describe('Wearer measurements', () => {
  it('accepts decimal and fractional lengths and rejects invalid entries', () => {
    expect(lengthValue('32 1/8')).toBe(32.125);
    expect(lengthValue('32-3/4')).toBe(32.75);
    expect(lengthValue('1/2')).toBe(0.5);
    expect(lengthValue('81,28')).toBe(81.28);
    for (const invalid of ['', '1/0', '4/3', '-1', '3cm', '1e4']) expect(lengthValue(invalid)).toBeNaN();
    expect(convertLength(32, 'in', 'cm')).toBe(81.28);
    expect(convertLength(81.28, 'cm', 'in')).toBe(32);
  });

  it('prompts at the calendar anniversary and handles leap years and undated profiles', () => {
    const confirmed = '2023-03-01T12:30:00Z';
    expect(measurementDue(confirmed, new Date('2024-03-01T12:29:59Z'))).toBe(false);
    expect(measurementDue(confirmed, new Date('2024-03-01T12:30:00Z'))).toBe(true);
    expect(measurementDue('2024-02-29T00:00:00Z', new Date('2025-02-28T00:00:00Z'))).toBe(true);
    expect(measurementDue(null)).toBe(true);
  });
});
