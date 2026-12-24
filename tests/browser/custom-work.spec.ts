import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { removeBrowserAccounts } from './cleanup';
import { expectFitsViewport, openShop, ShopApi, signIn } from './shop-fixture';

test('request a private design, revise the quote and cancel one garment', async ({ browser, page, baseURL }) => {
  const owner = 'browser-' + randomUUID() + '@example.test';
  const email = 'browser-' + randomUUID() + '@example.test';
  const password = 'Custom#' + randomUUID();
  const office = await browser.newContext({ viewport: { width: 360, height: 840 } });
  const setup = await browser.newContext();
  const api = new ShopApi(await setup.newPage());
  const studio = await office.newPage();
  page.setDefaultTimeout(30000);
  studio.setDefaultTimeout(30000);
  try {
    const shop = await openShop(api, new URL(baseURL!).origin, owner, password, 'Design studio ' + randomUUID().slice(0, 8));
    api.token = '';
    await api.send('POST', '/api/auth/register-customer', {
      firstName: 'Ada', lastName: 'Obi', phone: '+2348012345678', email, password, confirmPassword: password,
    });
    await page.setViewportSize({ width: 360, height: 840 });
    await signIn(page, shop + '/customer/login', email, password);
    await page.getByRole('link', { name: 'Custom designs', exact: true }).click();
    await page.getByRole('link', { name: 'Request a design' }).click();
    await page.getByLabel('Garment name').fill('Lace gown');
    await page.getByLabel('Design description').fill('Long sleeves and a back zip');
    await page.getByLabel('Quantity').fill('2');
    await page.getByLabel('Reference photos').setInputFiles({
      name: 'reference.png', mimeType: 'image/png',
      buffer: await page.screenshot({ clip: { x: 0, y: 0, width: 24, height: 24 } }),
    });
    await expect(page.getByAltText('Design reference 1')).toBeVisible();
    await page.getByRole('combobox', { name: 'Measurement profile' }).selectOption('new');
    await page.getByRole('textbox', { name: 'Measurement 1', exact: true }).fill('Bust');
    await page.getByRole('textbox', { name: 'Length (in) · Bust' }).fill('36 1/2');
    await expectFitsViewport(page);
    await page.screenshot({ path: 'artifacts/custom-request.png', fullPage: true });
    await page.getByRole('button', { name: 'Send design request' }).click();
    await expect(page.getByText('Requested', { exact: true })).toBeVisible();
    await signIn(studio, shop + '/login', owner, password);
    await studio.getByRole('link', { name: /Orders.*Review requests/ }).click();
    await studio.getByRole('link', { name: 'Custom designs and quotes' }).click();
    await studio.getByRole('link', { name: /Lace gown/ }).click();
    await expect(studio.getByText('Bust · 36.5 in')).toBeVisible();
    await studio.getByLabel('Price per garment').fill('55000');
    await studio.getByLabel('Completion date').fill('2099-06-01');
    await studio.getByRole('combobox', { name: 'Fabric provider' }).selectOption('customer');
    await expect(studio.getByLabel('Valid for')).toHaveValue('7');
    await studio.getByRole('button', { name: 'Send quote' }).click();
    await studio.getByRole('button', { name: 'Revise, extend or resend quote' }).click();
    await studio.getByLabel('Price per garment').fill('50000');
    await studio.getByRole('button', { name: 'Send quote' }).click();
    await expect(studio.getByText('Superseded')).toBeVisible();
    await expectFitsViewport(studio);
    await page.reload();
    await expect(page.getByRole('button', { name: 'Accept quote' })).toHaveCount(1);
    await page.screenshot({ path: 'artifacts/custom-quote.png', fullPage: true });
    page.once('dialog', dialog => dialog.accept());
    await page.getByRole('button', { name: 'Accept quote' }).click();
    await page.getByRole('link', { name: 'View accepted order' }).click();
    await expect(page.getByAltText('Design reference 1')).toBeVisible();
    await studio.reload();
    await studio.getByRole('link', { name: 'View accepted order' }).click();
    await studio.getByRole('combobox', { name: 'Order actions' }).selectOption('Discount');
    await studio.getByLabel('Amount (₦)').fill('10000');
    await studio.getByRole('button', { name: 'Discount', exact: true }).click();
    await expect(studio.getByText('₦90,000', { exact: true })).toBeVisible();
    await page.reload();
    await page.getByRole('combobox', { name: 'Order actions' }).selectOption('Request cancellation');
    await page.getByRole('combobox', { name: 'Apply to' }).selectOption('0');
    await page.getByLabel('Reason').fill('Only one gown needed');
    await page.getByRole('button', { name: 'Request cancellation' }).click();
    await expect(page.getByText('Cancellation requested · Work paused')).toHaveCount(1);
    await studio.reload();
    await expect(studio.getByRole('button', { name: 'Edit measurements and fabric' })).toHaveCount(1);
    await studio.getByRole('combobox', { name: 'Order actions' }).selectOption('Approve cancellation');
    await studio.getByRole('combobox', { name: 'Apply to' }).selectOption('0');
    studio.once('dialog', dialog => dialog.accept());
    await studio.getByRole('button', { name: 'Approve cancellation' }).click();
    await expect(studio.getByText('₦45,000', { exact: true })).toBeVisible();
    await page.reload();
    await expect(page.getByText('Garment cancelled')).toHaveCount(1);
    await expect(page.getByText('₦45,000', { exact: true })).toBeVisible();
    await expectFitsViewport(page);
  } finally {
    await Promise.allSettled([office.close(), setup.close()]);
    removeBrowserAccounts(owner, email);
  }
});
