import { expect, test } from '@playwright/test';

test('a slow sign-in completes once without losing the requested cart', async ({ page, baseURL }) => {
  const shop = new URL(baseURL!);
  shop.hostname = 'slow-login.' + shop.hostname;
  let requests = 0;
  await page.route('**/api/tenant/current', route => route.fulfill({ json: {
    name: 'Linen Studio', primaryColor: '#164A41', secondaryColor: '#C9A227', logoUrl: null,
  } }));
  await page.route('**/api/auth/refresh', route => route.fulfill({ status: 401, json: {} }));
  await page.route('**/api/cart{,/merge}', route => route.fulfill({ json: {
    items: [], total: 0, quantity: 0, currency: 'NGN', revision: 1,
  } }));
  await page.route('**/api/auth/login', async route => {
    requests++;
    // Reproduce a response that arrives just beyond the normal 15-second API deadline.
    await new Promise(resolve => setTimeout(resolve, 16_000));
    await route.fulfill({ json: {
      accessToken: 'test', session: { scope: 'tenant', role: 'Customer', user: { id: 'shopper' } },
    } });
  });
  await page.goto(shop.origin + '/customer/login?returnTo=%2Fcart');
  await page.getByLabel('Email', { exact: true }).fill('shopper@example.test');
  const password = page.getByLabel('Password', { exact: true });
  await password.fill('Test-only-123');
  await page.getByRole('button', { name: 'Show password' }).click();
  await expect(password).toHaveAttribute('type', 'text');
  await page.getByRole('button', { name: 'Hide password' }).click();
  await expect(password).toHaveAttribute('type', 'password');
  await expect(password).toHaveValue('Test-only-123');
  expect(requests).toBe(0);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page).toHaveURL(shop.origin + '/cart', { timeout: 40_000 });
  expect(requests).toBe(1);
});
