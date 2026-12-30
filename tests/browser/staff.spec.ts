import { expect, test, type Page } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { expectFitsViewport, openShop, ShopApi, signIn } from './shop-fixture';

async function readMail(email: string, subject: string) {
  const inbox = (process.env.E2E_MAILPIT_URL ?? 'http://127.0.0.1:8025') + '/api/v1';
  let id: string | undefined;
  await expect.poll(async () => {
    const response = await fetch(inbox + '/search?query=' + encodeURIComponent('to:' + email));
    const { messages }: { messages: { ID: string; Subject: string }[] } = await response.json();
    id = messages.find(message => message.Subject.includes(subject))?.ID;
    return !!id;
  }).toBe(true);
  return await (await fetch(inbox + '/message/' + id)).json() as { HTML: string; Text: string };
}

test('invite, verify, deactivate and leave a business', async ({ browser, page, baseURL }) => {
  test.skip(!process.env.E2E_ISOLATED || !process.env.E2E_MAILPIT, 'Requires a disposable database and Mailpit');
  const owner = 'browser-' + randomUUID() + '@example.test';
  const email = 'browser-' + randomUUID() + '@example.test';
  const password = 'Sew#' + randomUUID();
  const business = 'Bella ' + randomUUID().replace(/[^a-z]/g, '').slice(0, 8);
  page.setDefaultTimeout(30000);
  const setup = new ShopApi(page);
  const shop = await openShop(setup, baseURL!, owner, password, business);
  const customer = await setup.send<{ id: string }>('POST', '/api/backoffice/customers', {
    name: 'Bisi Cole', email: 'client@example.test', phone: '08012345678', unit: 'in',
  });
  const order = await setup.send<{ id: string }>('POST', '/api/backoffice/orders', {
    requestId: randomUUID(), walkInId: customer.id, method: 'Pickup',
    garments: [{ name: 'Shirt', price: 5000, quantity: 1, completionDate: '2099-01-01', fabricProvider: 'tailor' }],
  });
  const employee = await browser.newPage({ viewport: { width: 360, height: 800 } });
  try {
    const heading = await join(page, employee, baseURL!, shop, owner, email, password, business, false);
    await page.getByText('Roles & Permissions', { exact: true }).click();
    await page.getByLabel('Manage access').selectOption('role:Cutter');
    await page.getByText('Staff and learners', { exact: true }).click();
    await page.getByRole('checkbox', { name: 'Edit Staff', exact: true }).check();
    await expect(page.getByRole('checkbox', { name: 'View Staff', exact: true })).toBeChecked();
    await expectFitsViewport(page);
    await page.getByText('Preview changes').click();
    await expect(page.getByText('Affected employees (1)')).toBeVisible();
    await expect(page.getByText(/Gains:.*View Staff/)).toBeVisible();
    await expectFitsViewport(page);
    await page.screenshot({ path: 'artifacts/roles-mobile.png', fullPage: true });
    await page.getByRole('button', { name: 'Go back', exact: true }).click();
    await expect(page.getByText('Changes saved.', { exact: true })).toHaveCount(0);
    await page.getByText('Preview changes').click();
    await page.getByText('Confirm changes').click();
    await expect(page.getByText('Changes saved.', { exact: true })).toBeVisible();
    await expect(page.getByText('Preview changes')).toBeVisible();
    const workspace = await browser.newPage();
    workspace.setDefaultTimeout(30000);
    await workspace.setViewportSize({ width: 360, height: 800 });
    await signIn(workspace, shop + '/login', email, password);
    await expect(workspace.getByRole('heading', { name: 'My Tasks' })).toBeVisible();
    await workspace.goto(shop + '/backoffice/orders/' + order.id);
    await expect(workspace.getByRole('alert')).toContainText('permission');

    const memberOption = page.getByRole('option', { name: /Ada Bello .*Cutter/ });
    await page.getByLabel('Manage access').selectOption(await memberOption.getAttribute('value') as string);
    await page.getByRole('checkbox', { name: 'Receptionist', exact: true }).check();
    await page.getByText('Preview changes').click();
    await page.getByText('Confirm changes').click();
    await expect(page.getByText('Changes saved.', { exact: true })).toBeVisible();
    await workspace.bringToFront();
    await workspace.getByRole('button', { name: 'Record payment' }).click();
    await workspace.getByLabel(/Amount received/).fill('1000');
    await workspace.getByRole('button', { name: 'Save payment' }).click();
    await workspace.getByText('Payment history', { exact: true }).click();
    await expect(workspace.getByText('Correct payment', { exact: true })).toHaveCount(0);
    await expectFitsViewport(workspace);
    await workspace.evaluate(() => { window.print = () => {}; });
    await workspace.getByRole('button', { name: 'Print receipt' }).click();
    await workspace.emulateMedia({ media: 'print' });
    await expect(workspace.locator('.payment-receipt')).toContainText('Bisi Cole');
    await expect(workspace.locator('.studio')).toBeHidden();
    await workspace.evaluate(() => window.dispatchEvent(new Event('afterprint')));
    await workspace.emulateMedia({ media: 'screen' });
    await expect(workspace.locator('.payment-receipt')).toHaveCount(0);

    await page.bringToFront();
    // Recording a payment advances the shop revision. Start the next edit from the current version.
    await page.reload();
    await page.getByText('Roles & Permissions', { exact: true }).click();
    await page.getByLabel('Manage access').selectOption(await memberOption.getAttribute('value') as string);
    await page.getByText('Payments and receipts', { exact: true }).click();
    page.once('dialog', dialog => dialog.accept());
    await page.getByRole('checkbox', { name: 'Restrict View Balances', exact: true }).check();
    await page.getByText('Preview changes').click();
    await page.getByText('Confirm changes').click();
    await expect(page.getByText('Changes saved.', { exact: true })).toBeVisible();
    await workspace.bringToFront();
    await expect(workspace.getByRole('region', { name: 'Order payments' })).toHaveCount(0);
    await expect(workspace.getByText('Bisi Cole', { exact: true }).first()).toBeVisible();
    await workspace.close();
    await page.bringToFront();
    await page.getByText('All Staff', { exact: true }).click();
    await page.getByText('View profile').click();
    await expectFitsViewport(page);
    await page.screenshot({ path: 'artifacts/staff-mobile.png', fullPage: true });
    page.once('dialog', dialog => dialog.accept());
    await page.getByText('Deactivate', { exact: true }).click();
    await expect(page.getByText('Reactivate', { exact: true })).toBeVisible();
    await employee.reload();
    await employee.getByText('Leave business').click();
    await employee.getByLabel('Confirm password').fill(password);
    await employee.getByLabel(/I understand access/).check();
    await employee.getByText('Confirm departure').click();
    await expect(heading).toHaveCount(0);
    await page.reload();
    await page.getByText('Former Staff', { exact: true }).click();
    await expect(page.getByText('Ada Bello')).toBeVisible();
  } finally {
    await employee.close();
  }
});

async function join(page: Page, employee: Page, baseURL: string, shop: string, owner: string,
  email: string, password: string, business: string, learner: boolean) {
  await signIn(page, shop + '/login', owner, password);
  await page.getByRole('link', { name: 'Staff', exact: true }).click();
  await page.setViewportSize({ width: 360, height: 800 });
  await page.getByText('Invite staff', { exact: true }).click();
  await page.getByLabel('Email address').fill(email);
  if (learner) await page.getByRole('combobox', { name: 'Employment type' }).selectOption('Apprentice');
  await page.getByRole('checkbox', { name: learner ? 'Learner' : 'Cutter' }).check();
  await expectFitsViewport(page);
  await page.getByText('Save invitation').click();
  await expect(page.getByRole('cell', { name: email })).toBeVisible();
  await expectFitsViewport(page);
  const invitation = await readMail(email, 'Staff invitation');
  expect(invitation.HTML).toContain(business);
  expect(invitation.HTML.toLowerCase()).toContain('#302f2a');
  const link = invitation.Text.match(/https:\/\/\S+\/businesses#invite=[\w-]+/)![0];
  expect(new URL(link).origin).toBe(new URL(baseURL!).origin);

  employee.setDefaultTimeout(30000);
  await employee.goto(baseURL!);
  await new ShopApi(employee).send('POST', '/api/auth/register-tailor', {
    firstName: 'Ada', lastName: 'Bello', email, phone: '+2348012345678', password, confirmPassword: password,
  });
  await signIn(employee, link, email, password);
  await employee.getByText('Email me a verification code').click();
  const verification = await readMail(email, 'Verify your staff invitation');
  await employee.getByLabel('Email code').fill(verification.Text.match(/\b\d{8}\b/)![0]);
  await employee.getByText('Copy personal phone').click();
  await employee.getByRole('combobox', { name: 'Staff photograph' }).selectOption('upload');
  await employee.getByLabel('New staff photograph').setInputFiles({
    name: 'profile.png', mimeType: 'image/png',
    buffer: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=', 'base64'),
  });
  await expect(employee.getByAltText('Photograph preview')).toBeVisible();
  await expectFitsViewport(employee);
  await employee.getByText('Accept invitation').click();
  const heading = employee.getByRole('heading', { name: 'My Business Membership' });
  await expect(heading).toBeVisible();
  await expectFitsViewport(employee);
  await page.reload();
  await expect(page.getByText('Ada Bello')).toBeVisible();
  return heading;
}

test('dashboard shows manual payments, restores the period and adapts to a solo shop', async ({ page, baseURL }) => {
  test.skip(!process.env.E2E_ISOLATED, 'Requires a disposable database');
  const owner = 'owner-' + randomUUID() + '@example.test';
  const password = 'Sew#' + randomUUID();
  const business = 'Studio ' + randomUUID().replace(/[^a-z]/g, '').slice(0, 8);
  page.setDefaultTimeout(30000);
  const setup = new ShopApi(page);
  const shop = await openShop(setup, baseURL!, owner, password, business);
  const customer = await setup.send<{ id: string }>('POST', '/api/backoffice/customers', { name: 'Ada', unit: 'in' });
  const orders = '/api/backoffice/orders';
  const order = await setup.send<{ id: string }>('POST', orders, {
    requestId: randomUUID(), walkInId: customer.id, method: 'Pickup',
    garments: [{ name: 'Shirt', price: 5000, quantity: 1, completionDate: '2099-01-01', fabricProvider: 'tailor' }],
  });
  const path = orders + '/' + order.id;
  const { revision } = await setup.send<{ revision: number }>('GET', path);
  await page.setViewportSize({ width: 360, height: 800 });
  await signIn(page, shop + '/login', owner, password);
  await expect(page.getByRole('heading', { name: 'Business dashboard' })).toBeVisible();
  const period = page.getByLabel('Dashboard period');
  await period.selectOption('today');
  const received = page.getByRole('link', { name: /Payments received/ });
  await expect(received).toBeVisible();
  await expect(page.getByText('Assign work', { exact: true })).toHaveCount(0);
  await expectFitsViewport(page);
  await setup.send('POST', path + '/payments', { requestId: randomUUID(), revision, amount: 1500 });
  await expect(received).toContainText('1,500', { timeout: 45000 });
  await received.click();
  await expect(page.getByRole('heading', { name: /Payments received/ })).toContainText('1,500');
  await expectFitsViewport(page);
  await page.getByText(/Back to dashboard/).click();
  await expect(period).toHaveValue('today');
  await page.getByRole('link', { name: 'Record payment', exact: true }).click();
  await expect(page.locator('.dashboard-line a')).toHaveCount(1);
  await page.goto(shop + '/backoffice');
  await expect(period).toHaveValue('today');
  await expect(received).toBeVisible();
  await setup.send('PUT', orders + '/payments/settings', { version: 0, enabled: false, defaultPercent: null });
  await page.getByRole('button', { name: 'Refresh', exact: true }).click();
  await expect(received).toHaveCount(0);
  await expect(page.getByText('Record payment', { exact: true })).toHaveCount(0);
  await expect(page.getByRole('link', { name: /Total order value/ })).toContainText('5,000');
  await expectFitsViewport(page);
});

test('workshop assignments reach My Tasks and keep private details out', async ({ browser, page, baseURL }) => {
  test.skip(!process.env.E2E_ISOLATED || !process.env.E2E_MAILPIT, 'Requires a disposable database and Mailpit');
  const owner = 'owner-' + randomUUID() + '@example.test';
  const email = 'worker-' + randomUUID() + '@example.test';
  const password = 'Sew#' + randomUUID();
  const business = 'Studio ' + randomUUID().replace(/[^a-z]/g, '').slice(0, 8);
  page.setDefaultTimeout(30000);
  const setup = new ShopApi(page);
  const shop = await openShop(setup, baseURL!, owner, password, business);
  const customer = await setup.send<{ id: string }>('POST', '/api/backoffice/customers', {
    name: 'Private client', phone: '08012345678', unit: 'in',
  });
  const order = await setup.send<{ id: string }>('POST', '/api/backoffice/orders', {
    requestId: randomUUID(), walkInId: customer.id, method: 'Pickup',
    garments: [{ name: 'Shirt', price: 5000, quantity: 1, instructions: 'Blue cuffs', completionDate: '2099-01-01', fabricProvider: 'tailor' }],
  });
  const employee = await browser.newPage({ viewport: { width: 360, height: 800 } });
  const workspace = await browser.newPage({ viewport: { width: 360, height: 800 } });
  workspace.setDefaultTimeout(30000);
  try {
    await join(page, employee, baseURL!, shop, owner, email, password, business, false);
    await signIn(workspace, shop + '/login', email, password);
    await expect(workspace.getByRole('heading', { name: 'My Tasks' })).toBeVisible();
    await workspace.goto(shop + '/backoffice/tasks');
    await expect(workspace.getByText('No matching tasks.')).toBeVisible();
    await page.goto(shop + '/backoffice/tasks?all=1&order=' + order.id);
    await page.getByRole('checkbox', { name: 'Entire order' }).check();
    await page.getByRole('radio', { name: /Ada Bello/ }).check();
    await expect(page.getByText(/Unchanged .*check eligibility/)).toHaveCount(4);
    await expectFitsViewport(page);
    await page.getByText('Confirm assignments (1)').click();
    await workspace.bringToFront();
    await expect(workspace.getByText('Blue cuffs')).toBeVisible();
    await expect(workspace.getByText('Private client')).toHaveCount(0);
    await expect(workspace.locator('article')).toHaveCount(1);
    await workspace.getByText('Details and actions').click();
    await workspace.getByRole('button', { name: 'Start task' }).click();
    await expect(workspace.getByText(/Normal .*In progress/)).toBeVisible();
    await workspace.getByText('Report issue').click();
    await workspace.getByLabel('Description').fill('Check lining');
    await workspace.getByLabel('Work cannot continue').check();
    await expectFitsViewport(workspace);
    await workspace.getByText('Submit issue').click();
    await expect(workspace.getByText(/Normal .*Blocked/)).toBeVisible();
    await expect(workspace.getByText('Complete stage')).toHaveCount(0);
    await workspace.getByLabel('Resolution note').fill('Lining replaced');
    await workspace.getByText('Resolve issue').click();
    await workspace.getByText('Complete stage').click();
    await expect(workspace.getByText(/Normal .*Completed/)).toBeVisible();
    await workspace.getByRole('button', { name: 'Completed (1)' }).click();
    await expectFitsViewport(workspace);
  } finally {
    await workspace.close();
    await employee.close();
  }
});

test('learner completes training and accepts employment', async ({ browser, page, baseURL }) => {
  test.skip(!process.env.E2E_ISOLATED || !process.env.E2E_MAILPIT, 'Requires a disposable database and Mailpit');
  const owner = 'owner-' + randomUUID() + '@example.test';
  const email = 'learner-' + randomUUID() + '@example.test';
  const password = 'Sew#' + randomUUID();
  const business = 'Learning ' + randomUUID().replace(/[^a-z]/g, '').slice(0, 8);
  page.setDefaultTimeout(30000);
  const shop = await openShop(new ShopApi(page), baseURL!, owner, password, business);
  const employee = await browser.newPage({ viewport: { width: 360, height: 800 } });
  const workspace = await browser.newPage({ viewport: { width: 360, height: 800 } });
  workspace.setDefaultTimeout(30000);
  try {
    await join(page, employee, baseURL!, shop, owner, email, password, business, true);
    await page.getByRole('button', { name: 'Training', exact: true }).click();
    await page.getByLabel('Expected completion').fill('2099-01-01');
    await page.getByLabel('Specialization').fill('Sewing');
    await page.getByText('Save training plan').click();
    await expect(page.getByText('Training updated.')).toBeVisible();
    await page.getByLabel('New training task').fill('Hem a skirt');
    await page.getByText('Assign training task').click();
    await expect(page.getByText(/Hem a skirt .*Assigned/)).toBeVisible();
    await expectFitsViewport(page);
    await signIn(workspace, shop + '/login', email, password);
    await expect(workspace.getByRole('heading', { name: 'My Tasks' })).toBeVisible();
    await workspace.getByRole('button', { name: 'Menu', exact: true }).click();
    await workspace.getByRole('link', { name: 'Staff', exact: true }).click();
    await expect(workspace.getByText('All Staff')).toHaveCount(0);
    await workspace.getByText('Submit for review').click();
    await expect(workspace.getByText(/Hem a skirt .*Submitted/)).toBeVisible();
    await expectFitsViewport(workspace);
    await page.bringToFront();
    await page.reload();
    await page.getByRole('button', { name: 'Training', exact: true }).click();
    await page.getByLabel('Review feedback').fill('Neat seams');
    await page.getByText('Approve task').click();
    await expect(page.getByText(/Hem a skirt .*Reviewed/)).toBeVisible();
    await page.getByLabel('Final skills').fill('Hemming');
    await page.getByLabel('Final assessment').fill('Ready for work');
    await page.getByRole('checkbox', { name: 'Cutter' }).check();
    page.once('dialog', dialog => dialog.accept());
    await page.getByText('Complete and offer employment').click();
    await expect(page.getByText(/Offer expires/)).toBeVisible();
    expect((await readMail(email, 'Employment offer')).HTML).toContain('Cutter');
    await employee.reload();
    await expect(employee.getByText('Employment offer', { exact: true })).toBeVisible();
    await expect(employee.getByText('Open backoffice')).toHaveCount(0);
    await expectFitsViewport(employee);
    await employee.getByText('Accept employment').click();
    await expect(employee.getByText(/Cutter .*Full-time/)).toBeVisible();
    await expect(employee.getByText('Open backoffice', { exact: false })).toBeVisible();
  } finally {
    await workspace.close();
    await employee.close();
  }
});

test('personal name, photograph and verified sign-in address', async ({ page, baseURL }) => {
  test.skip(!process.env.E2E_ISOLATED || !process.env.E2E_MAILPIT, 'Requires a disposable database and Mailpit');
  const email = 'profile-' + randomUUID() + '@example.test';
  const next = 'next-' + randomUUID() + '@example.test';
  const password = 'Sew#' + randomUUID();
  await page.setViewportSize({ width: 360, height: 800 });
  await page.goto(baseURL!);
  await new ShopApi(page).send('POST', '/api/auth/register-tailor', {
    firstName: 'Ada', lastName: 'Bello', email, phone: '+2348012345678', password, confirmPassword: password,
  });
  await signIn(page, baseURL + '/login', email, password);
  const profile = page.locator('details').filter({ has: page.locator('summary', { hasText: 'Personal profile' }) });
  await profile.locator('summary').click();
  await profile.getByLabel('First name').fill('Adanna');
  await profile.getByRole('button', { name: 'Save name' }).click();
  await expect(profile.getByText('Name updated across your accounts.')).toBeVisible();
  await profile.getByLabel('Private photograph').setInputFiles({
    name: 'portrait.png', mimeType: 'image/png',
    buffer: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=', 'base64'),
  });
  await expect(profile.getByAltText('Photograph preview')).toBeVisible();
  await expectFitsViewport(page);
  await profile.getByRole('button', { name: 'Save photograph' }).click();
  await expect(profile.getByAltText('Personal photograph')).toBeVisible();
  await profile.getByRole('button', { name: 'Remove photograph' }).click();
  await expect(profile.getByAltText('Personal photograph')).toHaveCount(0);
  await profile.getByLabel('New email').fill(next);
  await profile.getByLabel('Current password').fill(password);
  await profile.getByRole('button', { name: 'Send email change code' }).click();
  const verification = await readMail(next, 'Verify your new email');
  await profile.getByLabel(/8-digit code sent/).fill(verification.Text.match(/\b\d{8}\b/)![0]);
  await expectFitsViewport(page);
  await profile.getByRole('button', { name: 'Verify and sign out everywhere' }).click();
  await expect(page.getByRole('button', { name: 'Sign in', exact: true })).toBeVisible();
  await readMail(email, 'Account details changed');
  await signIn(page, baseURL + '/login', next, password);
  await profile.locator('summary').click();
  await expect(profile.getByLabel('First name')).toHaveValue('Adanna');
});
