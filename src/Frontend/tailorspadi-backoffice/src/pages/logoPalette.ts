type RGB = [number, number, number];

function hex(rgb: RGB) {
  return '#' + rgb.map(value => Math.round(value).toString(16).padStart(2, '0')).join('').toUpperCase();
}

function luminance(rgb: RGB) {
  const [r, g, b] = rgb.map(channel => {
    const value = channel / 255;
    return value <= .04045 ? value / 12.92 : ((value + .055) / 1.055) ** 2.4;
  });
  return .2126 * r + .7152 * g + .0722 * b;
}

export function suggestLogoPalette(data: Uint8ClampedArray) {
  const groups = new Map<number, { rgb: RGB; count: number }>();
  for (let i = 0; i < data.length; i += 4) {
    if (data[i + 3] < 128) continue;
    const rgb: RGB = [data[i], data[i + 1], data[i + 2]];
    const key = (rgb[0] >> 5) * 64 + (rgb[1] >> 5) * 8 + (rgb[2] >> 5);
    const group = groups.get(key);
    if (group) group.count++;
    else groups.set(key, { rgb, count: 1 });
  }
  const ranked = [...groups.values()].sort((a, b) => b.count - a.count);
  if (!ranked.length) return { swatches: [], pair: null };

  // Ignore isolated noise, then prefer coloured ink over neutral backgrounds.
  const common = ranked.filter(group => group.count >= ranked[0].count * .002);
  const distinct: RGB[] = [];
  for (const { rgb } of common) {
    const similar = distinct.some(([r, g, b]) =>
      Math.hypot(r - rgb[0], g - rgb[1], b - rgb[2]) < 80);
    if (!similar) distinct.push(rgb);
    if (distinct.length === 4) break;
  }
  const swatches = distinct.map(hex);
  const inks = common.filter(({ rgb }) => Math.max(...rgb) - Math.min(...rgb) >= 32);
  const primary = (inks[0] ?? common.find(({ rgb }) => luminance(rgb) < .8) ?? common[0]).rgb;
  const brightness = luminance(primary);
  const candidates = inks.length ? inks : common;
  const accent = candidates.find(({ rgb }) => {
    const other = luminance(rgb);
    return (Math.max(brightness, other) + .05) / (Math.min(brightness, other) + .05) >= 3;
  });
  // A one-colour mark can still supply both a header and a visibly different accent.
  const toward = brightness < .18 ? 255 : 0;
  const secondary = accent?.rgb ?? primary.map(channel => channel * .25 + toward * .75) as RGB;
  return { swatches, pair: { primary: hex(primary), secondary: hex(secondary) } };
}
