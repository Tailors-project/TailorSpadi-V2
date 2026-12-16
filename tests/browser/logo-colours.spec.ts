import { expect, test } from '@playwright/test';

test('sample both branding colours from the visible logo on mobile', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const logo = await page.evaluate(() => {
    const canvas = document.createElement('canvas');
    canvas.width = 240;
    canvas.height = 320;
    const context = canvas.getContext('2d')!;
    context.fillStyle = '#1155AA';
    context.fillRect(0, 0, 120, 320);
    context.fillStyle = '#CC2277';
    context.fillRect(120, 0, 120, 160);
    return canvas.toDataURL();
  });
  const state = {
    step: 2, business: { businessName: 'Sample studio' },
    branding: { primaryColor: '#164A41', secondaryColor: '#C9A227', logoPreviewDataUrl: logo },
  };
  await page.route('**/api/auth/refresh', route => route.fulfill({ json: {
    accessToken: 'test', session: { scope: 'platform', user: { email: 'owner@example.test' } },
  } }));
  await page.route('**/api/onboarding', route => route.fulfill({ json: state }));
  await page.route('**/api/onboarding/branding', route => route.fulfill({ json: { ...state, step: 3 } }));
  await page.goto('/onboarding');
  const image = page.getByRole('img', { name: 'Logo preview' });
  await expect(page.getByRole('button', { name: 'Use these colours' })).toBeVisible();
  await expect(image).toBeHidden();
  await page.getByText('Pick a colour from the logo', { exact: true }).click();
  await image.click({ position: { x: 20, y: 30 } });
  await expect(page.getByLabel('Primary colour', { exact: true })).toHaveValue('#1155AA');
  await page.getByRole('radio', { name: 'Secondary' }).check();
  await image.click({ position: { x: 140, y: 170 } });
  await expect(page.getByText(/That part is transparent/)).toBeVisible();
  await expect(page.getByLabel('Secondary colour', { exact: true })).toHaveValue('#C9A227');
  await image.click({ position: { x: 140, y: 40 } });
  await expect(page.getByLabel('Secondary colour', { exact: true })).toHaveValue('#CC2277');
  await page.getByRole('button', { name: 'Use logo colour #CC2277' }).press('Enter');
  const saved = page.waitForRequest('**/api/onboarding/branding');
  await page.getByRole('button', { name: 'Continue' }).click();
  expect((await saved).postDataJSON()).toEqual({ primaryColor: '#1155AA', secondaryColor: '#CC2277' });
});
