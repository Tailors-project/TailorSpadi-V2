import { expect, type Page } from '@playwright/test';

const phone = '+2348012345678';

export interface StyleDraft {
  id: string;
  version: number;
  draft: Record<string, unknown>;
}

// Use the browser's trusted HTTPS connection and wildcard localhost resolution for API setup as well as UI.
export class ShopApi {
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

export async function openShop(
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

export async function signIn(page: Page, url: string, email: string, password: string) {
  await page.goto(url);
  await page.getByLabel('Email', { exact: true }).fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
}

export async function openStudioOrders(page: Page) {
  await page.getByRole('button', { name: 'Menu', exact: true }).click();
  await page.getByRole('navigation', { name: 'Workspace navigation' })
    .getByRole('link', { name: 'Orders', exact: true }).click();
}

export async function expectFitsViewport(page: Page) {
  const original = page.viewportSize()!;
  const widths = process.env.E2E_RESPONSIVE
    ? [320, 360, 375, 390, 412, 430, 768, 1024, 1280, 1440, 1920]
    : [original.width];
  try {
    for (const width of widths) {
      if (page.viewportSize()?.width !== width) await page.setViewportSize({ ...original, width });
      await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth),
        { message: `${new URL(page.url()).pathname} overflows at ${width}px`, timeout: 5000 }).toBeLessThanOrEqual(width + 1);
    }
  } finally {
    if (page.viewportSize()?.width !== original.width) await page.setViewportSize(original);
  }
}
