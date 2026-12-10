/** Onboarding accepts six-digit hex colors. Pick whichever text color has greater contrast. */
export function brandTextColor(background: string): '#000000' | '#ffffff' {
  const [red, green, blue] = [1, 3, 5].map(start => {
    const value = parseInt(background.slice(start, start + 2), 16) / 255;
    return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
  });
  const luminance = 0.2126 * red + 0.7152 * green + 0.0722 * blue;
  return (luminance + 0.05) / 0.05 >= 1.05 / (luminance + 0.05) ? '#000000' : '#ffffff';
}
