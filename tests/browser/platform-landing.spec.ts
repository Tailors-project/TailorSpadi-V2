import { expect, test } from '@playwright/test';
import { expectFitsViewport } from './shop-fixture';

test('featured styles rotate and keep manual playback settings when the feed refreshes', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'no-preference' });
  await page.clock.install();
  let feed = [
    { id: 'style1', slug: 'linen-tunic', name: 'Linen tunic', shopName: 'Test tailor',
      shopUrl: 'https://test.tailorspadi.localhost:8443/', price: 10000, currency: 'NGN',
      cover: { id: 'photo1', alt: 'Linen tunic', cropX: 50, cropY: 50 } },
  ];
  await page.route('**/api/discover/styles', route => route.fulfill({ json: feed }));
  await page.route('**/api/catalog/styles/*/photos/*', route => route.fulfill({ status: 404 }));
  await page.goto('/');
  const hero = page.locator('.hero-gallery');
  await expect(hero.locator('figcaption')).toContainText('Linen tunic');
  await expectFitsViewport(page);
  await expect(hero.locator('.hero-portrait a')).toHaveAttribute('href', /\/styles\/linen-tunic$/);
  await page.clock.fastForward(7000);
  await expect(hero.locator('figcaption')).toContainText('Forest Embroidered Agbada');
  await hero.getByRole('button', { name: 'Previous featured style' }).click();
  await expect(hero.getByRole('button', { name: 'Play rotation' })).toBeVisible();
  feed = [{ ...feed[0], id: 'style2', slug: 'new-shirt', name: 'New shirt' }, ...feed];
  await page.mouse.move(0, 0);
  await page.clock.fastForward(60000);
  await expect(page.locator('.discovery-grid')).toContainText('New shirt');
  await expect(hero.locator('figcaption')).toContainText('Linen tunic');
  await expect(hero.getByRole('button', { name: 'Play rotation' })).toBeVisible();
});

test('an empty feed shows full starter portraits and respects reduced motion', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.setViewportSize({ width: 320, height: 740 });
  await page.route('**/api/discover/styles', route => route.fulfill({ json: [] }));
  await page.goto('/');
  await expect(page.locator('.discovery-grid article')).toHaveCount(3);
  await expect(page.locator('.hero-portrait img')).toHaveCSS('object-fit', 'contain');
  await expect(page.locator('.discovery-card img').first()).toHaveCSS('object-fit', 'contain');
  await expect(page.getByRole('button', { name: 'Play rotation' })).toBeVisible();
  await page.getByRole('button', { name: 'Next featured style' }).click();
  await expect(page.locator('.hero-gallery figcaption')).toContainText('Ivory Senator Set');
  await page.getByRole('button', { name: 'Show Copper Aso Oke Ensemble' }).click();
  await expect(page.locator('.hero-gallery figcaption')).toContainText('Copper Aso Oke Ensemble');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});
