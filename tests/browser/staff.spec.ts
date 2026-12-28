import { expect, test } from '@playwright/test';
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
  const shop = await openShop(new ShopApi(page), baseURL!, owner, password, business);
  await signIn(page, shop + '/login', owner, password);
  await page.getByRole('link', { name: 'Staff', exact: true }).click();
  await page.setViewportSize({ width: 360, height: 800 });
  await page.getByText('Invite staff', { exact: true }).click();
  await page.getByLabel('Email address').fill(email);
  await page.getByRole('checkbox', { name: 'Cutter' }).check();
  await expectFitsViewport(page);
  await page.getByText('Save invitation').click();
  await expect(page.getByRole('cell', { name: email })).toBeVisible();
  await expectFitsViewport(page);
  const invitation = await readMail(email, 'Staff invitation');
  expect(invitation.HTML).toContain(business);
  expect(invitation.HTML.toLowerCase()).toContain('#302f2a');
  const link = invitation.Text.match(/https:\/\/\S+\/businesses#invite=[\w-]+/)![0];
  expect(new URL(link).origin).toBe(new URL(baseURL!).origin);

  const employee = await browser.newPage({ viewport: { width: 360, height: 800 } });
  employee.setDefaultTimeout(30000);
  try {
    await employee.goto(baseURL!);
    await new ShopApi(employee).send('POST', '/api/auth/register-tailor', {
      firstName: 'Ada', lastName: 'Bello', email, phone: '+2348012345678', password, confirmPassword: password,
    });
    await signIn(employee, link, email, password);
    await employee.getByText('Email me a verification code').click();
    const verification = await readMail(email, 'Verify your staff invitation');
    await employee.getByLabel('Email code').fill(verification.Text.match(/\b\d{8}\b/)![0]);
    await employee.getByText('Copy personal phone').click();
    await expectFitsViewport(employee);
    await employee.getByText('Accept invitation').click();
    const heading = employee.getByRole('heading', { name: 'My Business Membership' });
    await expect(heading).toBeVisible();
    await expectFitsViewport(employee);
    await page.reload();
    await expect(page.getByText('Ada Bello')).toBeVisible();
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
