import { describe, expect, it } from 'vitest';
import { brandTextColor } from './branding';

describe('text on a tailor’s brand colors', () => {
  it.each([
    ['#164A41', '#ffffff'],
    ['#C9A227', '#000000'],
    ['#FFFFF0', '#000000'],
    ['#290840', '#ffffff'],
  ])('uses readable text on %s', (background, expected) => {
    expect(brandTextColor(background)).toBe(expected);
  });
});
