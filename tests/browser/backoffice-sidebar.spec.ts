import { expect, test } from '@playwright/test';

test('owners can navigate the desktop sidebar and the mobile workspace menu', async ({ page, baseURL }) => {
  const shop = new URL(baseURL!);
  shop.hostname = 'studio-test.' + shop.hostname;
  await page.route('**/api/tenant/current', route => route.fulfill({ json: {
    name: 'Linen Studio', primaryColor: '#164A41', secondaryColor: '#C9A227', logoUrl: null,
  } }));
  await page.route('**/api/auth/refresh', route => route.fulfill({ json: {
    accessToken: 'test', session: { scope: 'tenant', role: 'TenantOwner', user: { email: 'test@example.test' } },
  } }));
  await page.route('**/api/backoffice/catalog/styles?**', route => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/backoffice/catalog/categories', route => route.fulfill({ json: [] }));
  await page.setViewportSize({ width: 1366, height: 768 });
  await page.goto(shop.origin + '/backoffice/styles');
  const nav = page.getByRole('navigation', { name: 'Workspace navigation' });
  await expect(nav.getByRole('link', { name: 'Catalog', exact: true })).toHaveAttribute('aria-current', 'page');
  await expect(page.getByText('Your catalog is ready for its first style')).toBeVisible();
  const content = page.locator('#workspace-content');
  expect((await nav.boundingBox())!.x).toBeLessThan((await content.boundingBox())!.x);
  await page.screenshot({ path: 'artifacts/backoffice-catalog-desktop.png' });

  await page.setViewportSize({ width: 390, height: 844 });
  const menu = page.getByRole('button', { name: 'Menu' });
  await expect(nav).toBeHidden();
  await menu.click();
  await expect(nav).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(menu).toBeFocused();
  await menu.click();
  await nav.getByRole('link', { name: 'Categories' }).click();
  await expect(page.getByRole('heading', { name: 'Categories' })).toBeVisible();
  await expect(nav).toBeHidden();
  await expect(content).toBeFocused();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
  await page.screenshot({ path: 'artifacts/backoffice-categories-mobile.png' });

  await page.route('**/api/backoffice/customers**', route => route.fulfill({ json: [] }));
  await menu.click();
  await nav.getByRole('link', { name: 'Customers' }).click();
  await page.getByRole('button', { name: 'New walk-in' }).click();
  const name = page.getByLabel('Customer name');
  await expect(name).toBeFocused();
  await name.fill('Ada');
  for (const leave of [false, true]) {
    const dialog = page.waitForEvent('dialog');
    await page.evaluate(() => history.back());
    const prompt = await dialog;
    expect(prompt.type()).toBe('confirm');
    if (leave) await prompt.accept();
    else {
      await prompt.dismiss();
      await expect(page).toHaveURL(/\/backoffice\/customers$/);
      await expect(name).toHaveValue('Ada');
    }
  }
  await expect(page.getByRole('heading', { name: 'Categories' })).toBeVisible();
});
