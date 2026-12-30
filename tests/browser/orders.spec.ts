import { expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { removeBrowserAccounts } from './cleanup';
import { expectFitsViewport, openShop, openStudioOrders, ShopApi, signIn, type StyleDraft } from './shop-fixture';

async function orderEmails(recipient: string): Promise<string[]> {
  const inbox = (process.env.E2E_MAILPIT_URL ?? 'http://127.0.0.1:8025') + '/api/v1';
  const response = await fetch(inbox + '/search?query=' + encodeURIComponent('to:' + recipient));
  expect(response.ok).toBe(true);
  const { messages }: { messages: { ID: string; Subject: string }[] } = await response.json();
  const orders = messages.filter(message => message.Subject.endsWith(' · Order update'));
  return Promise.all(orders.map(async ({ ID }) => {
    const email = await (await fetch(inbox + '/message/' + ID)).json();
    expect(email.Subject).toMatch(/^Order studio [a-f0-9]{8} · Order update$/);
    expect(email.HTML).toContain('View details');
    expect(email.To.map((to: { Address: string }) => to.Address)).toEqual([recipient]);
    return email.Text as string;
  }));
}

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
    await api.send('PUT', '/api/backoffice/orders/fulfillment', { pickup: true, delivery: true, version: 0 });
    const catalog = '/api/backoffice/catalog/styles';
    const draft = await api.send<StyleDraft>('POST', catalog);
    const saved = await api.send<StyleDraft>('PUT', catalog + '/' + draft.id, {
      version: draft.version,
      details: { ...draft.draft, name: 'Linen shirt', price: 9000, productionDays: 5, requiredMeasurements: ['Chest'] },
    });
    await api.send('POST', catalog + '/' + draft.id + '/publish', { version: saved.version });
    await page.setViewportSize({ width: 360, height: 820 });
    await page.goto(shop + '/styles');
    await page.getByRole('heading', { name: 'Linen shirt' }).waitFor();
    await expectFitsViewport(page);
    await page.getByRole('heading', { name: 'Linen shirt' }).click();
    await page.getByRole('button', { name: 'Add to cart', exact: true }).waitFor();
    await expectFitsViewport(page);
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
    await page.getByLabel('Receive garments by').selectOption('Delivery');
    await page.getByLabel('Delivery address').fill('10 Market Street, Lagos, Nigeria');
    await page.getByLabel('Preferred completion date').fill('2099-06-14');
    await expectFitsViewport(page);
    await page.screenshot({ path: 'artifacts/order-checkout.png', fullPage: true });
    await page.getByRole('button', { name: 'Place order' }).click();
    await expect(page.getByText('Pending approval', { exact: true })).toBeVisible();
    await expect(page.getByText('Measurements pending · Chest')).toHaveCount(2);
    await page.getByRole('link', { name: 'Skip to order total and actions' }).click();
    await expect(page.locator('#order-total')).toBeInViewport();
    await expectFitsViewport(page);
    const studio = await office.newPage();
    await signIn(studio, shop + '/login', owner, password);
    await openStudioOrders(studio);
    await studio.getByRole('link', { name: /Ada Okafor/ }).click();
    await expect(studio.getByText(/Preferred completion/)).toContainText('14 Jun 2099');
    await studio.getByLabel('Completion date for garment 1').fill('2099-06-13');
    await studio.getByRole('button', { name: 'Apply date to all garments' }).click();
    await expect(studio.getByLabel('Completion date for garment 2')).toHaveValue('2099-06-13');
    await expectFitsViewport(studio);
    await studio.screenshot({ path: 'artifacts/order-review.png', fullPage: true });
    await studio.getByRole('button', { name: 'Accept order' }).click();
    await expect(studio.getByRole('status')).toHaveText('Accepted');
    if (process.env.E2E_MAILPIT) {
      await expect.poll(() => orderEmails(owner)).toContainEqual(expect.stringContaining('New order'));
      await expect.poll(() => orderEmails(customer)).toContainEqual(expect.stringContaining('Order accepted'));
      const accepted = (await orderEmails(customer)).find(text => text.includes('Order accepted'))!;
      expect(accepted).toContain(page.url().split('#')[0]);
      expect(accepted).toContain(shop + '/customer/notifications');
    }
    await studio.locator('section.order-panel').first().getByRole('button', { name: 'Edit measurements and fabric' }).click();
    await studio.getByLabel('Wearer’s full name').fill('Tola Okafor');
    await studio.getByRole('textbox', { name: 'Chest (in)', exact: true }).fill('34 1/8');
    await studio.getByLabel('Record fabric received now').check();
    await studio.getByText('Add fabric details').click();
    await studio.getByLabel('Fabric type').fill('Linen');
    await studio.getByLabel('Private fabric notes').fill('Private shelf 2');
    // Exercise the gateway limit with a valid image padded to just under the 1 MB photo limit.
    const sample = await studio.screenshot({ clip: { x: 0, y: 0, width: 32, height: 32 } });
    await studio.getByLabel('Fabric photos').setInputFiles({
      name: 'fabric.png', mimeType: 'image/png', buffer: Buffer.concat([sample, Buffer.alloc(820000)]),
    });
    await expect(studio.getByAltText('Fabric sample 1')).toBeVisible();
    await expectFitsViewport(studio);
    await studio.screenshot({ path: 'artifacts/garment-preparation.png', fullPage: true });
    await studio.getByRole('button', { name: 'Save garment' }).click();
    await expect(studio.locator('section.order-panel').getByText(/Fabric received ·/)).toHaveCount(1);
    await studio.locator('section.order-panel').first().getByRole('button', { name: 'Edit measurements and fabric' }).click();
    await studio.getByText('Add fabric details').click();
    await expect(studio.getByAltText('Fabric sample 1')).toHaveAttribute('src', /^data:image\/webp/);
    await expect(studio.getByLabel('Private fabric notes')).toHaveValue('Private shelf 2');
    await studio.getByRole('button', { name: 'Cancel', exact: true }).click();
    await page.reload();
    await expect(page.getByText(/Tola Okafor/)).toBeVisible();
    await expect(page.getByText('Chest · 34.125 in')).toBeVisible();
    await expect(page.getByText('Measurements pending · Chest')).toHaveCount(1);
    await expect(page.getByText('Due 13 Jun 2099')).toHaveCount(2);

    await page.getByRole('link', { name: 'Order confirmation and PDF' }).click();
    await expect(page.getByText(/not proof of payment/)).toBeVisible();
    await expect(page.getByRole('link', { name: 'Share via WhatsApp' })).toHaveAttribute('href', /^https:\/\/wa.me\//);
    await expect(page.getByRole('combobox', { name: 'Document type' })).toHaveCount(0);
    const confirmation = page.waitForEvent('download', { timeout: 60000 });
    await page.getByRole('button', { name: 'Download PDF' }).click();
    await (await confirmation).saveAs('artifacts/6e-confirmation.pdf');
    await page.getByRole('link', { name: 'Back to order' }).click();

    await studio.getByRole('link', { name: 'Print documents and labels' }).click();
    // Start with an empty settings cache to exercise a failed unit lookup.
    await studio.reload();
    const kind = studio.getByRole('combobox', { name: 'Document type' });
    const settingsUrl = '**/api/backoffice/measurement-settings';
    await studio.route(settingsUrl, route => route.fulfill({ status: 503, json: {} }));
    await kind.selectOption('sheet');
    const documents = studio.locator('article.print-page');
    await expect(studio.getByText(/Could not confirm the shop/)).toBeVisible();
    await expect(documents).toHaveCount(0);
    await studio.unroute(settingsUrl);
    await studio.getByRole('button', { name: 'Retry', exact: true }).click();
    await expect(documents).toHaveCount(2);
    await expect(documents.first()).toContainText('Tola Okafor');
    await expect(documents.first()).toContainText('34.125 in');
    await expect(documents.first()).not.toContainText(/Private shelf|₦|@example/);
    await expectFitsViewport(studio);
    await studio.screenshot({ path: 'artifacts/6e-sheets.png', fullPage: true });
    const sheetPdf = studio.waitForEvent('download', { timeout: 60000 });
    await studio.getByRole('button', { name: 'Download PDF' }).click();
    await (await sheetPdf).saveAs('artifacts/6e-sheets.pdf');
    await studio.getByText(/Version history/).first().click();
    await studio.getByRole('radio', { name: /V1 · Superseded/ }).first().check();
    await studio.route('**/documents/sheet', route => route.fulfill({ status: 503, json: {} }), { times: 1 });
    await studio.evaluate(() => window.dispatchEvent(new Event('visibilitychange')));
    await expect(studio.getByText(/Document unavailable/)).toBeVisible();
    await expect(documents).toHaveCount(0);
    await studio.getByRole('button', { name: 'Retry', exact: true }).click();
    await expect(documents.first()).toContainText('Superseded');
    await expect(documents.first()).not.toContainText('34.125 in');
    const garmentNumber = await documents.first().locator('.print-number').innerText();
    await expect(documents.locator('svg, a')).toHaveCount(0);
    await studio.emulateMedia({ media: 'print' });
    await expect(kind).toBeHidden();
    await expect(documents.first()).toBeVisible();
    await studio.pdf({ path: 'artifacts/6e-reprint.pdf', preferCSSPageSize: true });
    await studio.emulateMedia({ media: 'screen' });
    await kind.selectOption('label');
    await expect(documents).toHaveCount(2);
    await expect(documents.first()).toContainText('Tola Okafor');
    await expect(documents.first()).not.toContainText(/Chest|34.125|₦|@example/);
    await expect(documents.first().locator('.print-number')).toHaveText(garmentNumber);
    await expect(documents.locator('svg, a')).toHaveCount(0);
    await expectFitsViewport(studio);
    const labelPdf = studio.waitForEvent('download', { timeout: 60000 });
    await studio.getByRole('button', { name: 'Download PDF' }).click();
    await (await labelPdf).saveAs('artifacts/6e-label-download.pdf');
    await studio.emulateMedia({ media: 'print' });
    await expect(kind).toBeHidden();
    await expect(documents.first()).toBeVisible();
    await studio.pdf({ path: 'artifacts/6e-labels.pdf', preferCSSPageSize: true });
    await studio.emulateMedia({ media: null });
    await studio.getByRole('button', { name: 'Clear selection' }).click();
    await studio.getByRole('checkbox', { name: /Tola Okafor/ }).check();
    await expect(documents).toHaveCount(1);
    await studio.getByRole('link', { name: 'Back to order' }).click();
    const workshop = await office.newPage();
    await workshop.goto(shop + '/backoffice/workshop');
    await workshop.getByRole('searchbox').fill(garmentNumber);
    await workshop.getByRole('button', { name: 'Apply filters' }).click();
    await expect(workshop.locator('a.order-panel')).toHaveCount(1);
    await workshop.getByRole('link', { name: new RegExp(garmentNumber) }).click();
    await expect(workshop.getByText('Chest · 34.125 in')).toBeVisible();
    await workshop.close();

    // A second customer tab should receive updates without refreshing the inbox.
    const inbox = await page.context().newPage();
    await inbox.goto(shop + '/customer/notifications');
    await inbox.getByRole('button', { name: 'Mark all as read' }).click();
    await expect(inbox.getByText('0 unread', { exact: true })).toBeVisible();
    await inbox.getByLabel('Email me order updates').uncheck();
    await expect(inbox.getByLabel('Email me order updates')).toBeEnabled();
    await expect(inbox.getByLabel('Email me order updates')).not.toBeChecked();
    const emailsBeforeOptOut = process.env.E2E_MAILPIT ? await orderEmails(customer) : [];
    await expectFitsViewport(inbox);

    await studio.getByLabel(/Delivery fee/).fill('2000');
    await studio.getByRole('button', { name: 'Send fee for approval' }).click();
    await expect(studio.getByText(/Next delivery .*Awaiting approval/)).toBeVisible();
    await expect(inbox.getByText('0 unread', { exact: true })).toHaveCount(0, { timeout: 30000 });
    await page.reload();
    await page.getByRole('button', { name: 'Approve fee' }).click();
    await expect(page.getByText('Balance · ₦20,000.00')).toBeVisible();
    await studio.reload();
    const production = studio.locator('form').filter({ has: studio.getByRole('heading', { name: 'Production' }) });
    await production.getByRole('checkbox').first().check();
    await production.getByLabel('Production stage').selectOption('Ready for collection');
    await production.getByRole('button', { name: /Update stage/ }).click();
    await studio.getByLabel(/Send garment 1/).check();
    await studio.getByLabel(/I confirm dispatch/).check();
    await studio.getByRole('button', { name: 'Dispatch garments' }).click();
    await expect(studio.getByText('Report failed delivery')).toBeVisible();
    await expectFitsViewport(studio);
    await page.reload();
    page.once('dialog', dialog => dialog.accept());
    await page.getByRole('button', { name: 'Confirm delivery' }).click();
    await expect(page.getByText(/^Delivered ·/).first()).toBeVisible();
    await expectFitsViewport(page);
    await inbox.reload();
    await expect(inbox.getByLabel('Email me order updates')).not.toBeChecked();
    await inbox.close();

    const reports = await office.newPage();
    await reports.goto(shop + '/backoffice/reports');
    await expect(reports.getByText('₦2,000.00', { exact: true })).toBeVisible();
    await expect(reports.getByText('₦20,000.00', { exact: true })).toHaveCount(2);
    await expectFitsViewport(reports);
    for (const [label, extension] of [['PDF', 'pdf'], ['Excel', 'xlsx']]) {
      const file = reports.waitForEvent('download', { timeout: 60000 });
      await reports.getByRole('button', { name: 'Download ' + label }).click();
      await (await file).saveAs('artifacts/order-report.' + extension);
    }
    await reports.close();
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
    await expect(studio.getByRole('status')).toHaveText('Accepted');
    await expect(studio.getByText('Chest · 38 in')).toBeVisible();
    await expectFitsViewport(studio);

    await studio.goto(shop + '/backoffice/customers');
    await studio.getByRole('link', { name: 'View Bola' }).click();
    await studio.getByRole('button', { name: 'Add wearer' }).click();
    await studio.getByLabel('Wearer’s full name').fill('Bisi Ade');
    await studio.getByRole('button', { name: 'Add measurement' }).click();
    await studio.getByLabel('Measurement 1', { exact: true }).fill('Waist');
    await studio.getByRole('textbox', { name: 'Value (in) · Waist' }).fill('28');
    await studio.getByRole('button', { name: 'Add ½ in to Waist' }).click();
    await studio.getByRole('button', { name: 'Save wearer' }).click();
    await expect(studio.getByRole('heading', { name: 'Bisi Ade' })).toBeVisible();
    await studio.getByRole('link', { name: 'New order' }).click();
    const wearers = studio.getByRole('combobox', { name: 'Wearer', exact: true });
    await expect(wearers).toBeVisible();
    await expect(wearers.getByRole('option', { name: 'Bisi Ade' })).toHaveCount(1);
    await wearers.selectOption({ label: 'Bisi Ade' }, { timeout: 10000 });
    await expect(studio.getByText('Waist · 28.5 in')).toBeVisible();
    await wearers.selectOption({ index: 0 });
    await studio.goto(shop + '/backoffice/measurements');
    await studio.getByRole('button', { name: 'Add template' }).click();
    await studio.getByLabel('Template name').last().fill('Kaftan');
    await studio.getByLabel('Measurements, separated by commas').last().fill('Chest, Back length');
    await studio.getByRole('button', { name: 'Save settings' }).click();
    await expect(studio.getByText('Settings saved.')).toBeVisible();
    await expectFitsViewport(studio);
    await studio.reload();
    await expect(studio.getByLabel('Template name').last()).toHaveValue('Kaftan');
    await studio.goto(shop + '/backoffice/orders');

    await page.goto(shop + '/styles');
    await page.getByRole('heading', { name: 'Linen shirt' }).click();
    await page.getByRole('button', { name: 'Add to cart', exact: true }).click();
    await page.getByRole('link', { name: 'View cart', exact: true }).click();
    await page.getByRole('link', { name: 'Continue with 1 available item' }).click();
    await expect(page.getByLabel('Receive garments by')).toHaveValue('Pickup');
    await expect(page.getByRole('button', { name: 'Place order' })).toBeEnabled();
    await page.getByRole('button', { name: 'Place order' }).click();
    await expect(page.getByText('Pending approval', { exact: true })).toBeVisible();
    await studio.reload();
    await studio.getByRole('link', { name: /Ada Okafor.*Pending approval/ }).click();
    await studio.getByRole('button', { name: 'Decline order' }).click();
    await studio.getByLabel('Reason shown to the customer').fill('Fully booked this month');
    await studio.getByRole('button', { name: 'Confirm decline' }).click();
    await expect(studio.getByRole('status')).toHaveText('Declined');
    await page.reload();
    await expect(page.getByText(/Fully booked this month/)).toBeVisible();
    if (process.env.E2E_MAILPIT) {
      await expect.poll(async () => (await orderEmails(owner)).filter(text => text.includes('New order')).length).toBe(2);
      expect(await orderEmails(customer)).toEqual(emailsBeforeOptOut);
    }
    await expect(page.getByText(/Awaiting customer fabric|Measurements pending/)).toHaveCount(0);
  } finally {
    await Promise.allSettled([office.close(), setup.close()]);
    removeBrowserAccounts(owner, customer);
  }
});
