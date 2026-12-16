import { describe, expect, it } from 'vitest';
import { suggestLogoPalette } from './logoPalette';

describe('logo colour suggestions', () => {
  it('skips similar blues and offers at most four distinct manual swatches', () => {
    const colours = [[16, 32, 128], [20, 46, 147], [8, 4, 116], [240, 244, 243],
      [20, 175, 110], [215, 70, 56], [255, 240, 12]];
    const pixels = new Uint8ClampedArray(colours.flatMap(rgb => [...rgb, 255]));
    expect(suggestLogoPalette(pixels).swatches).toEqual(['#102080', '#F0F4F3', '#14AF6E', '#D74638']);
  });

  it('uses coloured ink and a contrasting accent on a white background', () => {
    const pixels = [255, 255, 255, 255, 255, 255, 255, 255, 0, 32, 128, 255, 0, 210, 180, 255];
    expect(suggestLogoPalette(new Uint8ClampedArray(pixels)).pair)
      .toEqual({ primary: '#002080', secondary: '#00D2B4' });
  });

  it('derives a distinct accent for a single ink and ignores transparent pixels', () => {
    const pixels = new Uint8ClampedArray([255, 0, 0, 0, 0, 0, 0, 255]);
    expect(suggestLogoPalette(pixels).pair).toEqual({ primary: '#000000', secondary: '#BFBFBF' });
    expect(suggestLogoPalette(pixels.slice(0, 4)).pair).toBeNull();
  });
});
