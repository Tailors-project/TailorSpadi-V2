import { expect, test, type Page } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { removeBrowserAccounts } from './cleanup';

const phone = '+2348012345678';
const shirt = 'Linen Senator';

interface StyleDraft {
  id: string;
  version: number;
  draft: Record<string, unknown>;
}

// Use the browser's trusted HTTPS connection and wildcard localhost resolution for API setup as well as UI.
class ShopApi {
  token = '';

  constructor(readonly page: Page) {}

  async send<T = unknown>(method: string, path: string, data?: unknown, image?: string): Promise<T> {
    return await this.page.evaluate(
      async ({ method, path, data, image, token }) => {
        const headers = new Headers();
        if (token) headers.set('Authorization', 'Bearer ' + token);
        let body: FormData | string | undefined;
        if (image) {
          const bytes = Uint8Array.from(atob(image), (character) => character.charCodeAt(0));
          body = new FormData();
          body.append('file', new Blob([bytes], { type: 'image/png' }), 'shirt.png');
        } else if (data !== undefined) {
          headers.set('Content-Type', 'application/json');
          body = JSON.stringify(data);
        }
        const response = await fetch(path, { method, headers, body, credentials: 'omit' });
        if (!response.ok) throw new Error(method + ' ' + path + ' returned ' + response.status);
        const text = await response.text();
        return text ? JSON.parse(text) : null;
      },
      { method, path, data, image, token: this.token },
    );
  }

  async login(email: string, password: string) {
    this.token = '';
    this.token = (
      await this.send<{ accessToken: string }>('POST', '/api/auth/login', { email, password })
    ).accessToken;
  }
}

async function openShop(
  api: ShopApi,
  baseURL: string,
  email: string,
  password: string,
  businessName: string,
) {
  await api.page.goto(baseURL);
  await api.send('POST', '/api/auth/register-tailor', {
    firstName: 'Studio',
    lastName: 'Owner',
    email,
    phone,
    password,
    confirmPassword: password,
  });
  await api.login(email, password);
  const details = await api.send<{ draftId: string }>('PUT', '/api/onboarding/business', {
    businessName,
    description: 'Made-to-measure linen garments.',
    phone,
    whatsApp: phone,
    email,
    address: '12 Test Lane',
    city: 'Lagos',
    state: 'Lagos',
    country: 'Nigeria',
  });
  await api.send('PUT', '/api/onboarding/branding', { primaryColor: '#302f2a', secondaryColor: '#d9bd8e' });
  const complete = await api.send<{ subdomain: string }>('POST', '/api/onboarding/complete', {
    draftId: details.draftId,
    slugBase: null,
  });
  const shop = new URL(baseURL);
  shop.hostname = complete.subdomain + '.' + shop.hostname;
  await api.page.goto(shop.origin);
  await api.login(email, password);
  return shop.origin;
}

async function signIn(page: Page, url: string, email: string, password: string) {
  await page.goto(url);
  await page.getByLabel('Email', { exact: true }).fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
}

async function expectFitsViewport(page: Page) {
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBe(true);
}

test('publish a garment, browse on mobile, then review a measured cart on a second device', async ({
  browser,
  page,
  baseURL,
}) => {
  const id = randomUUID();
  const owner = 'phase2-owner-' + id + '@example.test';
  const shopper = 'phase2-shopper-' + id + '@example.test';
  const password = 'Tailor#' + id;
  const businessName = 'Linen Studio ' + id.slice(0, 8);
  const ownerContext = await browser.newContext({ viewport: { width: 1440, height: 900 } });
  const desktop = await browser.newContext({ viewport: { width: 1366, height: 900 } });
  const setup = await browser.newContext();
  const api = new ShopApi(await setup.newPage());
  const catalog = '/api/backoffice/catalog/styles';
  let photoStyle: string | undefined;

  try {
    const shop = await openShop(api, new URL(baseURL!).origin, owner, password, businessName);
    const draftId = (await api.send<StyleDraft>('POST', catalog)).id;
    photoStyle = draftId;

    // A real local image exercises decode, storage, private preview and public rendering without network fixtures.
    const image = await page.evaluate(() => {
      const canvas = document.createElement('canvas');
      canvas.width = 80;
      canvas.height = 120;
      const context = canvas.getContext('2d')!;
      context.fillStyle = '#25475c';
      context.fillRect(0, 0, canvas.width, canvas.height);
      return canvas.toDataURL('image/png').split(',')[1];
    });
    const photoId = (
      await api.send<{ id: string }>('POST', catalog + '/' + draftId + '/photos', undefined, image)
    ).id;
    const currentDraft = await api.send<StyleDraft>('GET', catalog + '/' + draftId);
    const details = {
      ...currentDraft.draft,
      name: shirt,
      description: 'A linen shirt tailored to your measurements.',
      price: 18000,
      productionDays: 7,
      requiredMeasurements: ['Chest'],
      photos: [{ id: photoId, alt: 'Navy linen', cropX: 50, cropY: 50 }],
      options: [
        {
          name: 'Color',
          values: [
            { name: 'Navy', available: true, photoId },
            { name: 'Cream', available: false, photoId: null },
          ],
        },
      ],
    };
    await api.send('PUT', catalog + '/' + draftId, { version: currentDraft.version, details });
    const secondDraft = await api.send<StyleDraft>('POST', catalog);
    const other = await api.send<StyleDraft>('PUT', catalog + '/' + secondDraft.id, {
      version: secondDraft.version,
      details: { ...secondDraft.draft, name: 'Linen Tunic', price: 14000 },
    });
    await api.send('POST', catalog + '/' + other.id + '/publish', { version: other.version });

    const studio = await ownerContext.newPage();
    await signIn(studio, shop + '/login', owner, password);
    await expect(studio).toHaveURL(/\/backoffice\/?$/);
    await studio.goto(shop + '/backoffice/styles/' + draftId + '/edit');
    await expect(studio.locator('.tenant-business .site-header')).toHaveCSS('background-color', 'rgb(48, 47, 42)');
    await studio.getByRole('button', { name: 'Preview', exact: true }).click();
    await expect(studio.getByRole('heading', { name: 'Mobile preview' })).toBeVisible();
    await studio.getByRole('button', { name: 'Style page', exact: true }).click();
    await expect(studio.getByText('Measurements required before you place your order.')).toBeVisible();
    const previewPhoto = studio.locator('.studio-phone img').first();
    await expect
      .poll(() => previewPhoto.evaluate((node) => (node as HTMLImageElement).naturalWidth))
      .toBeGreaterThan(0);
    await studio.getByRole('button', { name: 'Publish', exact: true }).click();
    await expect(studio.getByRole('heading', { name: 'Publish ' + shirt + '?' })).toBeVisible();
    await studio.getByRole('button', { name: 'Publish style', exact: true }).click();
    await expect(studio.getByText('Published', { exact: true })).toBeVisible();

    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto(shop);
    await expect(page.locator('.shop-header')).toHaveCSS('background-color', 'rgb(48, 47, 42)');
    await expect(page.locator('.shop-header')).toHaveCSS('border-bottom-color', 'rgb(217, 189, 142)');
    const navigation = page.getByRole('navigation', { name: 'Main navigation' });
    await expect(navigation.getByRole('link', { name: businessName, exact: true })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Explore the collection', level: 1 })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Shop collection' })).toBeVisible();
    await expect(page.getByRole('figure', { name: 'Featured styles' })).toBeVisible();
    await expect(page.locator('.collection .garment-card')).toHaveCount(2);
    await page.getByRole('link', { name: 'Browse styles', exact: true }).click();
    const cards = page.locator('.garment-card');
    await expect(cards).toHaveCount(2);
    const boxes = await Promise.all([cards.nth(0).boundingBox(), cards.nth(1).boundingBox()]);
    expect(Math.abs(boxes[0]!.y - boxes[1]!.y)).toBeLessThan(3);
    expect(boxes[1]!.x).toBeGreaterThan(boxes[0]!.x);
    await expectFitsViewport(page);
    await test.info().attach('mobile-catalog', { body: await page.screenshot(), contentType: 'image/png' });
    await page
      .getByRole('link')
      .filter({ has: page.getByRole('heading', { name: shirt }) })
      .click();
    await expect(page.getByRole('button', { name: /Cream.*Unavailable/ })).toHaveCount(0);
    await expect(page.getByText('Measurements required before you place your order.')).toBeVisible();
    const photo = page.locator('.gallery img').first();
    await expect
      .poll(() => photo.evaluate((node) => (node as HTMLImageElement).naturalWidth))
      .toBeGreaterThan(0);
    await expect(page.getByRole('button', { name: 'Add to cart', exact: true })).toHaveCSS('background-color', 'rgb(48, 47, 42)');
    await page.getByRole('button', { name: 'Add to cart', exact: true }).click();
    await page.getByRole('link', { name: 'View cart', exact: true }).click();
    await page.reload();
    await expect(page.getByRole('heading', { name: shirt })).toBeVisible();
    const guestCookie = (await page.context().cookies(shop)).find(
      (cookie) => cookie.name === '__Host-ts_guest_cart',
    );
    expect(guestCookie?.domain).toBe(new URL(shop).hostname);
    expect(guestCookie?.httpOnly).toBe(true);
    expect(guestCookie?.secure).toBe(true);
    expect(guestCookie?.expires).toBeGreaterThan(Date.now() / 1000);
    await page.getByRole('link', { name: 'Sign in to add measurements' }).click();
    await page.getByRole('link', { name: 'Create an account' }).click();
    await page.getByLabel('First name', { exact: true }).fill('Ada');
    await page.getByLabel('Last name', { exact: true }).fill('Okafor');
    await page.getByLabel('Email', { exact: true }).fill(shopper);
    await page.getByLabel('Password', { exact: true }).fill(password);
    await page.getByLabel('Confirm password', { exact: true }).fill(password);
    await page.getByRole('button', { name: 'Create account' }).click();
    await expect(page).toHaveURL(/\/cart\?item=/);
    await page.getByRole('button', { name: 'Create profile' }).click();
    await page.getByLabel('Profile name').fill('My shirts');
    await page.getByLabel('Measurement unit').selectOption('in');
    await page.getByLabel('Length (in)', { exact: true }).fill('38');
    await page.getByRole('button', { name: 'Save profile' }).click();
    await expect(page.getByText(/Chest.*38 in/)).toBeVisible();
    await page.getByLabel('Instructions for this garment').fill('Add a chest pocket');
    await page.getByRole('button', { name: 'Save instructions' }).click();
    await expect(page.getByRole('button', { name: 'Save instructions' })).toHaveCount(0);
    await page.getByRole('link', { name: 'Continue with 1 available item' }).click();
    await expect(page.getByText('Instructions · Add a chest pocket')).toBeVisible();
    await expectFitsViewport(page);

    const secondDevice = await desktop.newPage();
    await signIn(
      secondDevice,
      shop + '/customer/login?returnTo=' + encodeURIComponent('/cart/review'),
      shopper,
      password,
    );
    await expect(secondDevice.getByRole('heading', { name: 'Review your garments' })).toBeVisible();
    await expect(secondDevice.getByRole('heading', { name: shirt })).toBeVisible();
    await expect(secondDevice.getByText(/Chest.*38 in/)).toBeVisible();
    await expect(secondDevice.getByText('Instructions · Add a chest pocket')).toBeVisible();
    await expectFitsViewport(secondDevice);
    await test
      .info()
      .attach('desktop-cart-review', { body: await secondDevice.screenshot(), contentType: 'image/png' });
  } finally {
    await Promise.allSettled([ownerContext.close(), desktop.close()]);
    try {
      // Deleting via the catalog API releases the uploaded image through the application's storage adapter.
      if (photoStyle) {
        const style = await api.send<StyleDraft>('GET', catalog + '/' + photoStyle);
        await api.send('DELETE', catalog + '/' + photoStyle + '?version=' + style.version);
      }
    } finally {
      try {
        await setup.close();
      } finally {
        removeBrowserAccounts(owner, shopper);
      }
    }
  }
});
