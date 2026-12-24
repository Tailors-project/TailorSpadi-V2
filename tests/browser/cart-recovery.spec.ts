import { expect, test, type Page } from '@playwright/test';

function garment(id: string, styleName: string) {
  return {
    id, styleId: id, styleName, slug: id, quantity: 1, options: {}, instructions: '', profileId: null,
    acceptedPrice: 10000, currentPrice: 10000, isAvailable: true, priceChanged: false,
    requiredMeasurements: [], missingMeasurements: [], measurements: {}, unit: null,
  };
}

function cart(items: ReturnType<typeof garment>[], revision: number) {
  return { items, revision, quantity: items.length, total: items.length * 10000, currency: 'NGN' };
}

async function openCart(page: Page, baseURL: string) {
  const shop = new URL(baseURL);
  shop.hostname = 'studio-test.' + shop.hostname;
  await page.route('**/api/tenant/current', route => route.fulfill({ json: {
    name: 'Linen Studio', primaryColor: '#164A41', secondaryColor: '#C9A227', logoUrl: null,
  } }));
  await page.route('**/api/auth/refresh', route => route.fulfill({ json: {
    accessToken: 'test', session: { scope: 'tenant', role: 'Customer', user: { id: 'shopper' } },
  } }));
  await page.goto(shop.origin + '/cart');
}

test('a full saved cart stays editable until the guest merge can be retried', async ({ page, baseURL }) => {
  let saved = cart(Array.from({ length: 200 }, (_, i) => garment('item-' + i, 'Shirt ' + i)), 1);
  let blocked = false;
  let fetchedAfterBlock = false;
  await page.route('**/api/cart/merge', route => {
    expect(route.request().method()).toBe('POST');
    if (saved.items.length === 200) {
      blocked = true;
      return route.fulfill({ status: 400, json: {
        code: 'cart_limit', title: 'Use up to 200 cart lines with up to 999 garments per line.',
      } });
    }
    saved = cart([...saved.items, garment('guest', 'Guest tunic')], 3);
    return route.fulfill({ json: saved });
  });
  await page.route('**/api/cart', route => {
    expect(route.request().method()).toBe('GET');
    fetchedAfterBlock = blocked;
    return route.fulfill({ json: saved });
  });
  await page.route('**/api/cart/items/item-0', route => {
    expect(route.request().method()).toBe('DELETE');
    saved = cart(saved.items.slice(1), 2);
    return route.fulfill({ json: saved });
  });
  await openCart(page, baseURL!);
  const retry = page.getByRole('button', { name: 'Retry merge' });
  await expect(retry).toBeVisible();
  expect(fetchedAfterBlock).toBe(true);
  await expect(page.getByRole('article')).toHaveCount(200);
  await page.getByRole('article').first().getByRole('button', { name: 'Remove' }).click();
  await expect(page.getByRole('article')).toHaveCount(199);
  await retry.click();
  await expect(page.getByRole('heading', { name: 'Guest tunic' })).toBeVisible();
  await expect(page.getByRole('article')).toHaveCount(200);
  await expect(retry).toHaveCount(0);
});

test('a failed save preserves instructions and blocks review until discard or save', async ({ page, baseURL }) => {
  const shirt = garment('shirt', 'Linen shirt');
  let saved = cart([shirt], 1);
  await page.route('**/api/cart/merge', route => route.fulfill({ json: saved }));
  await page.route('**/api/cart', route => route.fulfill({ json: saved }));
  await page.route('**/api/cart/items/shirt', route => {
    expect(route.request().method()).toBe('PUT');
    const { expectedRevision, instructions } = route.request().postDataJSON();
    expect(expectedRevision).toBe(saved.revision);
    if (saved.revision === 1) {
      saved = cart([{ ...shirt, instructions: 'Long sleeves' }], 2);
      return route.fulfill({ status: 409, json: {
        code: 'cart_changed', title: 'Your cart changed on another device. Refresh it and try again.',
      } });
    }
    saved = cart([{ ...shirt, instructions }], 3);
    return route.fulfill({ json: saved });
  });
  await openCart(page, baseURL!);
  const note = page.getByLabel('Instructions for this garment');
  const save = page.getByRole('button', { name: 'Save instructions' });
  const review = page.getByRole('link', { name: 'Continue with 1 available item' });
  await note.fill('Add pockets');
  const refresh = page.waitForResponse(response => new URL(response.url()).pathname === '/api/cart');
  await save.click();
  await refresh;
  await expect(page.getByRole('alert')).toContainText('Your cart changed on another device');
  await expect(note).toHaveValue('Add pockets');
  await expect(review).toHaveCount(0);
  await page.getByRole('button', { name: 'Discard instructions' }).click();
  await expect(note).toHaveValue('Long sleeves');
  await expect(review).toBeVisible();
  await note.fill('Long sleeves and pockets');
  await expect(review).toHaveCount(0);
  await save.click();
  await review.click();
  await expect(page.getByRole('heading', { name: 'Review your garments' })).toBeVisible();
  await expect(page.getByText(/Instructions.*Long sleeves and pockets/)).toBeVisible();
});
