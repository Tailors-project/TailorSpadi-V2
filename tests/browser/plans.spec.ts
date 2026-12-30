import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { expectFitsViewport, openShop, ShopApi, signIn } from './shop-fixture';

test('plan configuration and business comparison before activation', async ({ page, browser, baseURL }) => {
  test.skip(!process.env.E2E_ISOLATED || !process.env.E2E_ADMIN_PASSWORD, 'Requires isolated seeded platform');
  const viewport = { width: 360, height: 800 };
  const owner = 'plans-' + randomUUID() + '@example.test';
  const password = 'Sew#' + randomUUID();
  const business = 'Studio ' + randomUUID().replace(/[^a-z]/g, '').slice(0, 8);
  page.setDefaultTimeout(30000);
  await page.setViewportSize(viewport);
  const shop = await openShop(new ShopApi(page), baseURL!, owner, password, business);
  const admin = await browser.newPage({ viewport });
  admin.setDefaultTimeout(30000);
  try {
    await signIn(admin, baseURL + '/admin/login', 'seed@example.test', process.env.E2E_ADMIN_PASSWORD!);
    await admin.getByRole('link', { name: 'Subscription plans' }).click();
    await admin.getByLabel('Choose a plan').selectOption('starter');
    await admin.getByLabel('Price (NGN)').first().fill('3500');
    await admin.getByLabel('Enabled').first().check();
    await admin.getByLabel('Published styles').fill('55');
    await expectFitsViewport(admin);
    await admin.getByRole('button', { name: 'Save plan' }).click();
    await expect(admin.getByText('Settings saved.')).toBeVisible();
    await admin.reload();
    await admin.getByLabel('Choose a plan').selectOption('starter');
    await expect(admin.getByLabel('Published styles')).toHaveValue('55');
  } finally {
    await admin.close();
  }
  await signIn(page, shop + '/login', owner, password);
  await page.getByRole('button', { name: 'Menu' }).click();
  await page.getByRole('link', { name: 'Subscription', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Before launch' })).toBeVisible();
  await expect(page.getByText('₦3,500.00 for 1 month')).toBeVisible();
  await expectFitsViewport(page);
});
