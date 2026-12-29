import { expect, test } from '@playwright/test';
import { expectFitsViewport } from './shop-fixture';

test('the style gallery rotates independently of the login form', async ({ page }) => {
  await page.clock.install();
  await page.goto('/login');
  const gallery = page.getByRole('complementary', { name: 'Style gallery' });
  const photo = gallery.getByRole('img');
  await expect(photo).toBeVisible();
  const first = await photo.getAttribute('src');
  await page.getByLabel('Email', { exact: true }).fill('tailor@example.test');
  await page.clock.runFor(8100);
  await expect(photo).not.toHaveAttribute('src', first!);
  await gallery.getByRole('button', { name: 'Pause slideshow' }).click();
  const paused = await photo.getAttribute('src');
  await page.clock.runFor(8100);
  await expect(photo).toHaveAttribute('src', paused!);
  await gallery.getByRole('button', { name: 'Next style' }).click();
  await expect(photo).not.toHaveAttribute('src', paused!);
  await expect(page.getByLabel('Email', { exact: true })).toHaveValue('tailor@example.test');
});

test('mobile recovery keeps the form first and respects reduced motion', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/forgot-password');
  const gallery = page.getByRole('complementary', { name: 'Style gallery' });
  await expect(gallery).toBeVisible();
  await expect(gallery.getByRole('button', { name: 'Pause slideshow' })).toHaveCount(0);
  const form = await page.locator('form').boundingBox();
  const aside = await gallery.boundingBox();
  expect(aside!.y).toBeGreaterThanOrEqual(form!.y + form!.height);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
});

test('an open form picks up newly published styles without resetting input', async ({ page }) => {
  const starter = { name: 'Forest agbada', alt: 'Green agbada', image: '/style-gallery/forest-agbada.webp' };
  let published = false;
  await page.route('**/api/style-gallery', route => route.fulfill({
    json: published ? [{ ...starter, name: 'New ivory senator', image: '/style-gallery/ivory-senator.webp' }] : [starter],
  }));
  await page.clock.install();
  await page.goto('/login');
  await expect(page.getByText('Forest agbada', { exact: true })).toBeVisible();
  await page.getByLabel('Email', { exact: true }).fill('tailor@example.test');
  published = true;
  await page.clock.runFor(15100);
  await expect(page.getByText('New ivory senator', { exact: true })).toBeVisible();
  await expect(page.getByLabel('Email', { exact: true })).toHaveValue('tailor@example.test');
});

test('admin can preview a file and publish its caption and position', async ({ page }) => {
  const slide = { id: 'example-id', name: 'Ivory Senator', alt: 'Ivory tunic', position: 1, image: '/style-gallery/ivory-senator.webp' };
  let published = false;
  await page.route('**/api/admin/auth/refresh', route => route.fulfill({
    json: { accessToken: 'test', session: { scope: 'admin', role: 'PlatformAdmin', user: { email: 'admin@example.test' } } },
  }));
  await page.route('**/api/admin/overview', route => route.fulfill({ json: { role: 'Super', businesses: {} } }));
  await page.route('**/api/style-gallery', route => route.fulfill({ json: published ? [slide] : [] }));
  await page.route('**/api/admin/style-gallery', async route => {
    const body = route.request().postDataBuffer()!.toString('latin1');
    expect(body).toContain('name="file"');
    expect(body).toContain('Ivory Senator');
    expect(body).toContain('Ivory tunic');
    published = true;
    await route.fulfill({ json: slide.id });
  });
  await page.goto('/admin/style-gallery');
  await page.getByLabel('Outfit photo').setInputFiles('src/Frontend/tailorspadi-shared/public/style-gallery/ivory-senator.webp');
  await expect(page.getByAltText('Selected outfit')).toBeVisible();
  await expectFitsViewport(page);
  await page.getByLabel('Style name').fill(slide.name);
  await page.getByLabel('Photo description').fill(slide.alt);
  await page.getByRole('button', { name: 'Upload and publish' }).click();
  await expect(page.getByText('Style uploaded and published.')).toBeVisible();
  await expect(page.getByAltText(slide.alt, { exact: true })).toBeVisible();
});
