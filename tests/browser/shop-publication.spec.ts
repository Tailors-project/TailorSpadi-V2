import { expect, test } from '@playwright/test';

test('a shared style stops showing its price and photos after unpublishing and returning via Back', async ({ page, baseURL }) => {
  const shop = new URL(baseURL!);
  shop.hostname = 'studio-test.' + shop.hostname;
  const url = shop.origin + '/styles/linen';
  let published = true;
  const style = {
    id: 'shirt', slug: 'linen', orderable: true,
    details: {
      name: 'Linen shirt', price: 18000, currency: 'NGN', requiredMeasurements: [],
      photos: [{ id: 'navy', alt: 'Navy linen' }, { id: 'white', alt: 'White linen' }],
    },
  };
  await page.addInitScript(() => {
    Object.defineProperty(navigator, 'share', { value: undefined });
    Object.defineProperty(navigator, 'clipboard', {
      value: { writeText: async (text: string) => { document.body.dataset.copied = text; } },
    });
  });
  await page.route('**/api/**', route => {
    const path = new URL(route.request().url()).pathname;
    if (path === '/api/tenant/current') return route.fulfill({ json: {
      name: 'Linen Studio', primaryColor: '#164A41', secondaryColor: '#C9A227',
    } });
    if (path === '/api/auth/refresh') return route.fulfill({ status: 401, json: {} });
    if (path === '/api/cart') return route.fulfill({ json: { quantity: 0, items: [] } });
    if (path === '/api/catalog/styles/linen' && published) return route.fulfill({ json: style });
    if (path.includes('/photos/')) return route.fulfill({
      path: 'src/Frontend/tailorspadi-shared/public/style-gallery/ivory-senator.webp',
    });
    if (path === '/api/catalog/categories') return route.fulfill({ json: [] });
    if (path === '/api/catalog/styles') return route.fulfill({ json: { items: [], total: 0, page: 1, pageSize: 12 } });
    return route.fulfill({ status: 404, json: {} });
  });
  await page.goto(url);
  await expect(page.locator('.price')).toContainText('18,000');
  await page.getByRole('button', { name: 'View photo 2' }).click();
  await expect(page.locator('.gallery img').first()).toHaveAttribute('src', /photos\/white$/);
  await page.getByRole('button', { name: 'Copy link' }).click();
  await expect(page.locator('body')).toHaveAttribute('data-copied', url);
  await page.getByRole('link', { name: 'Browse styles' }).click();
  await expect(page.getByRole('searchbox')).toBeVisible();
  published = false;
  await page.goBack();
  await expect(page.getByRole('heading', { name: 'Style unavailable' })).toBeVisible();
  await expect(page.locator('.price, .gallery')).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Add to cart' })).toHaveCount(0);
});
