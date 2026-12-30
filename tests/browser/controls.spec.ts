import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { expectFitsViewport, openShop, ShopApi, signIn } from './shop-fixture';

test('commercial activation, suspension, appeal and voluntary closure', async ({ browser, page, baseURL }) => {
  test.skip(!process.env.E2E_ISOLATED || !process.env.E2E_ADMIN_PASSWORD || !process.env.E2E_CONTROLS,
    'Requires an isolated, unactivated server and disposable shops');
  const viewport = { width: 360, height: 800 };
  const owner = 'access-' + randomUUID() + '@example.test';
  const password = 'Sew#' + randomUUID();
  const business = 'Studio ' + randomUUID().replace(/[^a-z]/g, '').slice(0, 8);
  page.setDefaultTimeout(45000);
  await page.setViewportSize(viewport);
  const shop = await openShop(new ShopApi(page), baseURL!, owner, password, business);
  const admin = await browser.newPage({ viewport });
  admin.setDefaultTimeout(45000);
  try {
    await signIn(admin, baseURL + '/admin/login', 'seed@example.test', process.env.E2E_ADMIN_PASSWORD!);
    await admin.getByRole('link', { name: 'Subscription plans' }).click();
    await admin.getByLabel('Choose a plan').selectOption('starter');
    await admin.getByLabel('Price (NGN)').first().fill('3500');
    await admin.getByLabel('Enabled').first().check();
    await admin.getByRole('button', { name: 'Save plan' }).click();
    await expect(admin.getByText('Settings saved.')).toBeVisible();
    await admin.getByRole('link', { name: 'Subscription payments' }).click();
    await admin.getByText('Bank accounts', { exact: true }).click();
    await admin.getByLabel('Bank name').fill('Fictional Bank');
    await admin.getByLabel('Account name').fill('Demo TailorSpadi');
    await admin.getByLabel('Account number').fill('0' + Date.now().toString().slice(-9));
    await admin.getByLabel('Primary', { exact: true }).check();
    await admin.getByRole('button', { name: 'Save bank account' }).click();
    await expect(admin.getByText('Bank account saved.')).toBeVisible();
    await admin.getByRole('link', { name: 'Platform settings' }).click();
    await admin.getByLabel('Public announcement').fill('Test shops only');
    await admin.getByLabel(/I have reviewed/).check();
    await admin.getByRole('button', { name: 'Save platform settings' }).click();
    await expect(admin.getByText('Settings saved.')).toBeVisible();
    await expectFitsViewport(admin);
    await admin.getByLabel(/I verified/).check();
    await admin.getByRole('button', { name: 'Activate commercial plans' }).click();
    await expect(admin.getByText(/Active since/)).toBeVisible();
    await admin.getByRole('link', { name: 'Business directory' }).click();
    await admin.getByLabel('Search businesses').fill(owner);
    await admin.getByLabel('Search businesses').press('Enter');
    await admin.getByRole('link', { name: business, exact: true }).click();
    await admin.getByText('Controls', { exact: true }).click();
    async function act(label: string) {
      const panel = admin.locator('details').filter({ has: admin.locator('summary', { hasText: label }) });
      await panel.locator('summary').click();
      await panel.locator('textarea').fill('QA business review');
      if (label.startsWith('Permanently')) await panel.getByRole('checkbox').check();
      await expectFitsViewport(admin);
      const response = admin.waitForResponse(result => result.request().method() === 'POST' && result.url().endsWith('/controls'));
      await panel.getByRole('button', { name: label }).click();
      expect((await response).ok()).toBeTruthy();
      await expect(panel).toHaveCount(0);
    }
    await act('Suspend business');
    await signIn(page, baseURL + '/login', owner, password);
    await page.getByText('Submit appeal or get help').click();
    await page.getByLabel('Subject', { exact: true }).fill('Please review suspension');
    await page.getByLabel('Description', { exact: true }).fill('Review the business documents.');
    await expectFitsViewport(page);
    await page.getByRole('button', { name: 'Submit request' }).click();
    await expect(page.getByText(/Please review suspension/).first()).toBeVisible();
    await act('Reactivate business');
    await signIn(page, shop + '/login', owner, password);
    await page.getByRole('button', { name: 'Menu' }).click();
    await page.getByRole('link', { name: 'Business settings', exact: true }).click();
    await page.locator('summary', { hasText: 'Request closure' }).click();
    await page.getByLabel(/I acknowledge/).check();
    await expectFitsViewport(page);
    await page.getByRole('button', { name: 'Request closure' }).click();
    await expect(page.getByText(/Awaiting Super Admin review/)).toBeVisible();
    await admin.reload();
    await expect(admin.getByText(/Awaiting Super Admin review/)).toBeVisible();
    await act('Permanently close business');
    await admin.getByRole('link', { name: 'Audit history' }).click();
    await admin.getByLabel('Business, action or ID').fill(business);
    await admin.getByRole('button', { name: 'Search history' }).click();
    await expect(admin.getByText('tenant.close')).toBeVisible();
    await expectFitsViewport(admin);
  } finally {
    await admin.close();
  }
});
