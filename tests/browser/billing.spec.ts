import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { expectFitsViewport, openShop, ShopApi, signIn } from './shop-fixture';

test('manual subscription review and reversal', async ({ browser, page, baseURL }) => {
  test.skip(!process.env.E2E_ISOLATED || !process.env.E2E_ADMIN_PASSWORD || !process.env.E2E_BILLING,
    'Requires an isolated activated fixture with Starter monthly pricing and Mailpit');
  const viewport = { width: 360, height: 800 };
  const owner = 'billing-' + randomUUID() + '@example.test';
  const password = 'Sew#' + randomUUID();
  const business = 'Studio ' + randomUUID().replace(/[^a-z]/g, '').slice(0, 8);
  const reference = 'TEST-' + randomUUID().slice(0, 8).toUpperCase();
  page.setDefaultTimeout(45000);
  await page.setViewportSize(viewport);
  const shop = await openShop(new ShopApi(page), baseURL!, owner, password, business);
  const admin = await browser.newPage({ viewport });
  admin.setDefaultTimeout(45000);
  try {
    await signIn(admin, baseURL + '/admin/login', 'seed@example.test', process.env.E2E_ADMIN_PASSWORD!);
    await admin.getByRole('link', { name: 'Subscription payments' }).click();
    await admin.getByText('Bank accounts', { exact: true }).click();
    await admin.getByLabel('Bank name').fill('Fictional Bank');
    await admin.getByLabel('Account name').fill('Demo TailorSpadi');
    await admin.getByLabel('Account number').fill('0' + Date.now().toString().slice(-9));
    await admin.getByLabel('Primary', { exact: true }).check();
    await admin.getByRole('button', { name: 'Save bank account' }).click();
    await expect(admin.getByText('Bank account saved.')).toBeVisible();
    await expectFitsViewport(admin);
    await signIn(page, shop + '/login', owner, password);
    await page.getByRole('button', { name: 'Menu' }).click();
    await page.getByRole('link', { name: 'Custom Roles', exact: true }).click();
    const unpriced = page.getByRole('dialog', { name: 'Custom Roles' });
    await expect(unpriced.getByText('Pricing currently unavailable')).toBeVisible();
    await expectFitsViewport(page);
    await unpriced.getByRole('link', { name: 'Contact Support' }).click();
    await expect(page.getByLabel('Subject', { exact: true })).toHaveValue('Custom Roles on Professional');
    await page.getByRole('button', { name: 'Menu' }).click();
    await page.getByRole('link', { name: 'Reports', exact: true }).click();
    const dialog = page.getByRole('dialog', { name: 'Reports' });
    await expect(dialog).toBeVisible();
    await expectFitsViewport(page);
    await dialog.getByRole('button', { name: 'Maybe later' }).click();
    await expect(dialog).toBeHidden();
    await page.getByRole('link', { name: 'Reports', exact: true }).click();
    await dialog.getByRole('link', { name: 'Upgrade plan' }).click();
    await expect(page.getByText('Minimum qualifying plan')).toBeVisible();
    await expectFitsViewport(page);
    await page.getByRole('link', { name: 'Return to previous screen' }).click();
    await page.getByRole('button', { name: 'Menu' }).click();
    await page.getByRole('link', { name: 'Subscription', exact: true }).click();
    await page.getByText('Review free trial', { exact: true }).click();
    await page.getByRole('button', { name: 'Start Free Trial' }).click();
    await expect(page.getByRole('heading', { name: 'Starter trial' })).toBeVisible();
    await page.getByLabel('Transfer reference').fill(reference);
    await expectFitsViewport(page);
    await page.getByRole('button', { name: 'Submit payment reference' }).click();
    await expect(page.getByText('Payment verification pending', { exact: true })).toBeVisible();
    await admin.getByLabel('Business name or shop address').fill(business);
    await admin.getByRole('button', { name: 'Search', exact: true }).click();
    await admin.getByRole('button', { name: new RegExp(business) }).click();
    await expect(admin.getByText('Reference ' + reference)).toBeVisible();
    await expectFitsViewport(admin);
    admin.on('dialog', dialog => dialog.accept());
    await admin.getByRole('button', { name: 'Approve payment' }).click();
    await expect(admin.getByRole('heading', { name: 'Starter plan' })).toBeVisible();
    await page.reload();
    await expect(page.getByRole('heading', { name: 'Starter plan' })).toBeVisible();
    await page.getByText('Change plan at renewal or cancel subscription').click();
    await expectFitsViewport(page);
    await admin.getByRole('button', { name: 'Preview reversal' }).click();
    await expect(admin.getByText(/Access changes from/)).toBeVisible();
    await admin.getByLabel('Reason', { exact: true }).fill('Duplicate test payment');
    await admin.getByRole('button', { name: 'Confirm reversal' }).click();
    await expect(admin.getByRole('heading', { name: 'Starter trial' })).toBeVisible();
    await page.reload();
    await expect(page.getByText(/Reversed on/)).toBeVisible();
    const inbox = process.env.E2E_MAILPIT_URL + '/api/v1';
    await expect.poll(async () => {
      const response = await fetch(inbox + '/search?query=' + encodeURIComponent('to:' + owner));
      const { messages } = await response.json();
      for (const item of messages) {
        const mail = await (await fetch(inbox + '/message/' + item.ID)).json();
        if (mail.Text.includes('payment was reversed')) return mail.HTML.includes('View subscription');
      }
      return false;
    }, { timeout: 60000 }).toBe(true);
  } finally {
    await admin.close();
  }
});
