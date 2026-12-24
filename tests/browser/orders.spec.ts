import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { removeBrowserAccounts } from './cleanup';
import { expectFitsViewport, openShop, ShopApi, signIn, type StyleDraft } from './shop-fixture';

test('submit a measured-later order, review dates and record a walk-in', async ({ browser, page, baseURL }) => {
  const id = randomUUID();
  const owner = 'browser-' + randomUUID() + '@example.test';
  const customer = 'browser-' + id + '@example.test';
  const password = 'Checkout#' + id;
  const office = await browser.newContext({ viewport: { width: 360, height: 840 } });
  const setup = await browser.newContext();
  const api = new ShopApi(await setup.newPage());
  try {
    const shop = await openShop(api, new URL(baseURL!).origin, owner, password, 'Order studio ' + id.slice(0, 8));
    const catalog = '/api/backoffice/catalog/styles';
    const draft = await api.send<StyleDraft>('POST', catalog);
    const saved = await api.send<StyleDraft>('PUT', catalog + '/' + draft.id, {
      version: draft.version,
      details: { ...draft.draft, name: 'Linen shirt', price: 9000, productionDays: 5, requiredMeasurements: ['Chest'] },
    });
    await api.send('POST', catalog + '/' + draft.id + '/publish', { version: saved.version });
    await page.setViewportSize({ width: 360, height: 820 });
    await page.goto(shop + '/styles');
    await page.getByRole('heading', { name: 'Linen shirt' }).click();
    await page.getByRole('button', { name: 'Add to cart', exact: true }).click();
    await page.getByRole('link', { name: 'View cart', exact: true }).click();
    await page.getByRole('button', { name: 'Increase quantity of Linen shirt' }).click();
    await page.getByRole('link', { name: 'Continue with 2 available items' }).click();
    await page.getByRole('link', { name: 'Sign in to place order' }).click();
    await page.getByRole('link', { name: 'Create an account' }).click();
    await page.getByLabel('First name', { exact: true }).fill('Ada');
    await page.getByLabel('Last name', { exact: true }).fill('Okafor');
    await page.getByLabel('Email', { exact: true }).fill(customer);
    await page.getByLabel('Password', { exact: true }).fill(password);
    await page.getByLabel('Confirm password', { exact: true }).fill(password);
    await page.getByRole('button', { name: 'Create account' }).click();
    await expect(page).toHaveURL(/\/cart\/review$/);
    await page.getByLabel('Preferred completion date').fill('2099-06-14');
    await expectFitsViewport(page);
    await page.screenshot({ path: 'artifacts/order-checkout.png', fullPage: true });
    await page.getByRole('button', { name: 'Place order' }).click();
    await expect(page.getByText('Pending approval', { exact: true })).toBeVisible();
    await expect(page.getByText('Measurements pending · Chest')).toHaveCount(2);
    await expectFitsViewport(page);
    const studio = await office.newPage();
    await signIn(studio, shop + '/login', owner, password);
    await studio.getByRole('link', { name: /Orders.*Review requests/ }).click();
    await studio.getByRole('link', { name: /Ada Okafor/ }).click();
    await expect(studio.getByText(/Preferred completion/)).toContainText('14 Jun 2099');
    await studio.getByLabel('Completion date for garment 1').fill('2099-06-13');
    await studio.getByRole('button', { name: 'Apply date to all garments' }).click();
    await expect(studio.getByLabel('Completion date for garment 2')).toHaveValue('2099-06-13');
    await expectFitsViewport(studio);
    await studio.screenshot({ path: 'artifacts/order-review.png', fullPage: true });
    await studio.getByRole('button', { name: 'Accept order' }).click();
    await expect(studio.getByText('Accepted', { exact: true })).toBeVisible();
    await page.reload();
    await expect(page.getByText('Due 13 Jun 2099')).toHaveCount(2);
    await page.getByRole('link', { name: 'All orders' }).click();
    await expect(page.getByText('Accepted', { exact: true })).toBeVisible();

    await api.send('POST', '/api/backoffice/customers', { name: 'Bola', unit: 'in', measurements: { Chest: 38 } });
    await studio.getByRole('link', { name: 'All orders' }).click();
    await studio.getByRole('link', { name: 'New walk-in order' }).click();
    await studio.getByRole('button', { name: 'Bola' }).click();
    await studio.getByLabel('Garment name').fill('Kaftan');
    await studio.getByLabel('Price (₦)').fill('20000');
    await studio.getByLabel('Completion date').fill('2099-06-30');
    await expectFitsViewport(studio);
    await expect(studio.locator('.studio-skip')).not.toBeInViewport();
    await studio.screenshot({ path: 'artifacts/order-walk-in.png', fullPage: true });
    await studio.getByRole('button', { name: 'Create order' }).click();
    await expect(studio.getByText('Accepted', { exact: true })).toBeVisible();
    await expect(studio.getByText('Chest · 38 in')).toBeVisible();
    await expectFitsViewport(studio);

    await page.goto(shop + '/styles');
    await page.getByRole('heading', { name: 'Linen shirt' }).click();
    await page.getByRole('button', { name: 'Add to cart', exact: true }).click();
    await page.getByRole('link', { name: 'View cart', exact: true }).click();
    await page.getByRole('link', { name: 'Continue with 1 available item' }).click();
    await page.getByRole('button', { name: 'Place order' }).click();
    await expect(page.getByText('Pending approval', { exact: true })).toBeVisible();
    await studio.getByRole('link', { name: 'All orders' }).click();
    await studio.getByRole('link', { name: /Ada Okafor.*Pending approval/ }).click();
    await studio.getByRole('button', { name: 'Decline order' }).click();
    await studio.getByLabel('Reason shown to the customer').fill('Fully booked this month');
    await studio.getByRole('button', { name: 'Confirm decline' }).click();
    await expect(studio.getByText('Declined', { exact: true })).toBeVisible();
    await page.reload();
    await expect(page.getByText(/Fully booked this month/)).toBeVisible();
  } finally {
    await Promise.allSettled([office.close(), setup.close()]);
    removeBrowserAccounts(owner, customer);
  }
});
