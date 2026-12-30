// @vitest-environment jsdom
import { BusinessAccess } from 'tailorspadi-shared';
import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { createMemoryRouter, RouterProvider } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ManagedStyle, StyleDetails } from 'tailorspadi-shared';
import { CustomerDetail, Customers } from '../pages/Customers';
import { PhotoFields } from './StyleFields';
import { StyleEditor } from './StyleEditor';
import { CatalogList } from './CatalogList';
import { reviewChanges } from './catalog';

const { api } = vi.hoisted(() => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));
vi.mock('tailorspadi-shared', async (original) => ({
  ...(await original<typeof import('tailorspadi-shared')>()),
  useAuth: () => ({ api }),
  useMeasurementSettings: () => ({ data: { unit: 'in', templates: [], fields: [] } }),
}));
const base = '/backoffice/catalog/styles';
const details: StyleDetails = {
  name: 'Linen Senator',
  categoryId: null,
  description: '',
  price: 18000,
  previousPrice: null,
  productionDays: 5,
  currency: 'NGN',
  available: true,
  photos: [],
  options: [],
  requiredMeasurements: [],
};
function record(live: boolean): ManagedStyle {
  return {
    id: 'style1',
    slug: live ? 'linen-senator' : null,
    version: 1,
    status: live ? 'published' : 'draft',
    draft: structuredClone(details),
    live: live ? structuredClone(details) : null,
    publishedAtUtc: null,
    featuredOrder: null,
  };
}
function show(path = '/backoffice/styles/style1/edit', actions: string[] | null = null) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  const router = createMemoryRouter([
    { path: '/backoffice/styles', element: <CatalogList /> },
    { path: '/backoffice/styles/:id/edit', element: <StyleEditor /> },
    { path: '/backoffice/customers', element: <Customers /> },
    { path: '/backoffice/customers/:kind/:id', element: <CustomerDetail /> },
  ], { initialEntries: ['/backoffice/styles', path] });
  render(
    <QueryClientProvider client={client}>
      <BusinessAccess.Provider value={actions}><RouterProvider router={router} /></BusinessAccess.Provider>
    </QueryClientProvider>,
  );
  return router;
}
function loadStyle(style: ManagedStyle) {
  api.get.mockImplementation(async (path: string) => ({ data: path.endsWith('/categories') ? [] : style }));
}
beforeEach(() => vi.resetAllMocks());
afterEach(cleanup);
afterEach(() => vi.restoreAllMocks());

describe('catalog management', () => {
  it('lets the editor cancel or confirm Back with a changed homepage position', async () => {
    loadStyle(record(true));
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    const router = show();
    fireEvent.change(await screen.findByLabelText('Featured position'), { target: { value: '1' } });
    await act(() => router.navigate(-1));
    await waitFor(() => expect(confirm).toHaveBeenCalledOnce());
    expect(screen.getByLabelText('Featured position')).toBeTruthy();
    api.get.mockResolvedValue({ data: { items: [], total: 0 } });
    await act(() => router.navigate(-1));
    await screen.findByText('Style catalog');
    expect(confirm).toHaveBeenCalledTimes(2);
  });

  it('guards a failed save and allows catalog navigation after retry', async () => {
    const style = record(false);
    loadStyle(style);
    api.put.mockRejectedValueOnce(new Error('Offline'))
      .mockImplementation(async (_path, body) => ({ data: { ...style, draft: body.details, version: 2 } }));
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    show();
    fireEvent.change(await screen.findByLabelText('Style name'), { target: { value: 'Indigo' } });
    fireEvent.click(screen.getByText('Save draft'));
    await screen.findByText('Changes not saved');
    fireEvent.click(screen.getByText('Back to catalog'));
    await waitFor(() => expect(confirm).toHaveBeenCalledTimes(1));
    expect(screen.getByDisplayValue('Indigo')).toBeTruthy();
    fireEvent.click(screen.getByText('Retry'));
    await screen.findByText('Saved');
    api.get.mockResolvedValue({ data: { items: [], total: 0 } });
    fireEvent.click(screen.getByText('Back to catalog'));
    await screen.findByText('Style catalog');
    expect(confirm).toHaveBeenCalledTimes(1);
  });

  it('keeps selection order and retries only outstanding photos after a partial upload', async () => {
    let draft = structuredClone(details);
    const edit = (update: (previous: StyleDetails) => StyleDetails) => { draft = update(draft); };
    api.post.mockResolvedValueOnce({ data: { id: 'front' } }).mockRejectedValueOnce(new Error('Offline'))
      .mockResolvedValueOnce({ data: { id: 'back' } });
    render(<PhotoFields value={draft} styleId="style1" edit={edit} onUploadState={vi.fn()} />);
    const files = ['front.png', 'back.png'].map(name => new File(['image'], name, { type: 'image/png' }));
    fireEvent.change(screen.getByLabelText('Upload photos'), { target: { files } });
    fireEvent.click(await screen.findByRole('button', { name: 'Retry remaining photos' }));
    await waitFor(() => expect(draft.photos.map(photo => photo.id)).toEqual(['front', 'back']));
    expect(api.post.mock.calls.map(([, body]) => body.get('file').name)).toEqual(['front.png', 'back.png', 'back.png']);
  });

  it('keeps failed uploads visible until the tailor retries or skips them', async () => {
    loadStyle(record(false));
    api.post.mockRejectedValueOnce(new Error('Offline'));
    show();
    const files = [new File(['image'], 'shirt.png', { type: 'image/png' })];
    fireEvent.change(await screen.findByLabelText('Upload photos'), { target: { files } });
    await screen.findByText('Changes not saved');
    for (const name of ['Publish', 'Preview', 'Save draft']) {
      expect(screen.getByRole('button', { name }).hasAttribute('disabled')).toBe(true);
    }
    fireEvent.click(screen.getByRole('button', { name: 'Skip remaining photos' }));
    expect(screen.getByText('Saved')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Publish' }).hasAttribute('disabled')).toBe(false);
  });

  it('adds suggested and custom measurements and restores a suggestion when removed', async () => {
    loadStyle(record(false));
    show();
    const suggestions = await screen.findByLabelText('Suggested measurements');
    fireEvent.change(suggestions, { target: { value: 'Shoulder width' } });
    expect(screen.queryByRole('option', { name: 'Shoulder width' })).toBeNull();
    const custom = screen.getByLabelText('Custom measurement name');
    fireEvent.change(custom, { target: { value: 'shoulder WIDTH' } });
    fireEvent.click(screen.getByRole('button', { name: 'Add field' }));
    expect(screen.getByText('Enter a new measurement name.')).toBeTruthy();
    fireEvent.change(custom, { target: { value: 'Shoulder to elbow' } });
    fireEvent.keyDown(custom, { key: 'Enter' });
    expect(screen.getByRole('button', { name: 'Remove measurement Shoulder to elbow' })).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: 'Remove measurement Shoulder width' }));
    expect(screen.getByRole('option', { name: 'Shoulder width' })).toBeTruthy();
  });

  it('can review an older draft with an unfinished option group after the option editor is removed', async () => {
    const style = record(false);
    const colour = { name: 'Colour', values: [{ name: 'Navy', available: true, photoId: null }] };
    style.draft.options = [colour, { name: 'Option 2', values: [] }];
    loadStyle(style);
    api.put.mockImplementation(async (_path, body) => ({ data: { ...style, draft: body.details, version: 2 } }));
    show();
    const publish = await screen.findByRole('button', { name: 'Publish' });
    expect(screen.queryByRole('heading', { name: 'Style options' })).toBeNull();
    fireEvent.click(publish);
    await screen.findByRole('heading', { name: 'Publish Linen Senator?' });
    expect(api.put).toHaveBeenCalledWith(base + '/style1', {
      version: 1, details: { ...style.draft, options: [colour] },
    });
  });

  it('reviews only changed fields and labels additions and removals', () => {
    const style = record(true);
    style.live!.options = [
      {
        name: 'Color',
        values: [
          { name: 'Navy', available: true, photoId: null },
          { name: 'Cream', available: true, photoId: null },
        ],
      },
    ];
    style.draft.options = [{ name: 'Color', values: [{ name: 'Navy', available: false, photoId: null }] }];
    style.draft.price = 20000;
    const changes = reviewChanges(style, []);
    expect(changes.map((change) => change.field)).toEqual(['Price', 'Color / Navy', 'Color / Cream']);
    expect(changes[2].after).toBe('Removed');
  });
  it('exposes incomplete, published and pending status filters', async () => {
    api.get.mockResolvedValue({ data: { items: [], total: 0, page: 1, pageSize: 15 } });
    show('/backoffice/styles');
    await screen.findByText('Your catalog is ready for its first style');
    fireEvent.change(screen.getByLabelText('Publication status'), { target: { value: 'pending' } });
    await waitFor(() =>
      expect(api.get).toHaveBeenCalledWith(
        base,
        expect.objectContaining({ params: expect.objectContaining({ status: 'pending' }) }),
      ),
    );
  });
  it('waits for the draft save before reviewing and publishing a price change', async () => {
    let style = record(true);
    loadStyle(style);
    api.put.mockImplementation(async (_path, body) => {
      style = { ...style, draft: body.details, version: 2, status: 'pending' };
      return { data: style };
    });
    api.post.mockImplementation(async () => ({
      data: { ...style, version: 3, status: 'published', live: style.draft },
    }));
    show();
    fireEvent.change(await screen.findByLabelText('Price (₦)', { exact: true }), {
      target: { value: '20000' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Publish changes' }));
    await screen.findByText('Review changes to Linen Senator');
    expect(api.post).not.toHaveBeenCalled();
    expect(screen.getByText(/18,000.*20,000/)).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: 'Publish changes' }));
    await waitFor(() => expect(api.post).toHaveBeenCalledWith(base + '/style1/publish', { version: 2 }));
    await screen.findByText('Published', { exact: true });
  });
  it('discards against the version returned by an already-running autosave', async () => {
    let style = record(true);
    loadStyle(style);
    let finishSave!: () => void;
    api.put.mockImplementation(
      (_path, body) =>
        new Promise((resolve) => {
          finishSave = () => {
            style = { ...style, version: 2, status: 'pending', draft: body.details };
            resolve({ data: style });
          };
        }),
    );
    api.post.mockImplementation(async () => ({
      data: { ...style, version: 3, status: 'published', draft: style.live },
    }));
    show();
    fireEvent.change(await screen.findByLabelText('Style name'), { target: { value: 'New Senator' } });
    await waitFor(() => expect(api.put).toHaveBeenCalled(), { timeout: 3000 });
    fireEvent.click(screen.getByRole('button', { name: 'Discard unpublished edits' }));
    await screen.findByText('Discard unpublished changes to New Senator?');
    fireEvent.click(screen.getByRole('button', { name: 'Discard edits' }));
    expect(api.post).not.toHaveBeenCalled();
    await act(async () => finishSave());
    await waitFor(() => expect(api.post).toHaveBeenCalledWith(base + '/style1/discard', { version: 2 }));
    expect(((await screen.findByLabelText('Style name')) as HTMLInputElement).value).toBe('Linen Senator');
    expect(api.put).toHaveBeenCalledTimes(1);
  });
  it('keeps edits available when draft saving fails', async () => {
    const style = record(false);
    loadStyle(style);
    api.put
      .mockRejectedValueOnce(new Error('Network down'))
      .mockImplementation(async (_path, body) => ({ data: { ...style, draft: body.details, version: 2 } }));
    show();
    fireEvent.change(await screen.findByLabelText('Style name'), { target: { value: 'Indigo jacket' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save draft' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Retry' }));
    await waitFor(() => expect(api.put).toHaveBeenCalledTimes(2));
    expect((screen.getByLabelText('Style name') as HTMLInputElement).value).toBe('Indigo jacket');
  });

  it('preserves photo order and clears color links when a linked photo is removed', async () => {
    const style = record(false);
    style.draft.photos = [
      { id: 'navy', alt: 'Navy shirt', cropX: 50, cropY: 50 },
      { id: 'cream', alt: 'Cream shirt', cropX: 30, cropY: 65 },
    ];
    style.draft.options = [{ name: 'Color', values: [{ name: 'Navy', available: true, photoId: 'navy' }] }];
    api.get.mockImplementation(async (path: string) => {
      if (path.includes('/photos/')) return new Promise(() => {});
      return { data: path.endsWith('/categories') ? [] : style };
    });
    api.put.mockImplementation(async (_path, body) => ({
      data: { ...style, version: 2, draft: body.details },
    }));
    show();
    fireEvent.click(await screen.findByRole('button', { name: 'Move photo 2 earlier' }));
    expect((screen.getByLabelText('Photo 1 description') as HTMLInputElement).value).toBe('Cream shirt');
    fireEvent.click(screen.getByRole('button', { name: 'Remove photo 2' }));
    fireEvent.click(screen.getByRole('button', { name: 'Save draft' }));
    await waitFor(() =>
      expect(api.put).toHaveBeenCalledWith(base + '/style1', {
        version: 1,
        details: expect.objectContaining({
          photos: [style.draft.photos[1]],
          options: [{ name: 'Color', values: [{ name: 'Navy', available: true, photoId: null }] }],
        }),
      }),
    );
  });
});

describe('walk-in customers', () => {
  it('keeps contacts read-only when the employee can only view customers', async () => {
    api.get.mockResolvedValue({ data: [{ id: 'ada', name: 'Ada', kind: 'walk-in', measurements: {} }] });
    show('/backoffice/customers', ['ViewCustomers']);
    expect(await screen.findByRole('link', { name: 'View Ada' })).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Edit Ada' })).toBeNull();
    expect(screen.queryByText('New walk-in')).toBeNull();
  });

  it('focuses the active customer and protects unsaved measurements until cancellation', async () => {
    api.get.mockResolvedValue({ data: ['Ada', 'Ben'].map(name => ({
      id: name, name, kind: 'walk-in', unit: 'cm', measurements: {},
    })) });
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    show('/backoffice/customers');
    fireEvent.click(await screen.findByRole('button', { name: 'Edit Ada' }));
    expect(document.activeElement).toBe(screen.getByLabelText('Customer name'));
    expect(screen.getByRole('button', { name: 'Edit Ben' }).hasAttribute('disabled')).toBe(true);
    expect(screen.getByText('New walk-in').hasAttribute('disabled')).toBe(true);
    fireEvent.click(screen.getByText('Add measurement'));
    fireEvent.click(screen.getByRole('link', { name: 'View Ben' }));
    await waitFor(() => expect(confirm).toHaveBeenCalledOnce());
    expect(window.dispatchEvent(new Event('beforeunload', { cancelable: true }))).toBe(false);
    fireEvent.click(screen.getByText('Cancel'));
    expect(window.dispatchEvent(new Event('beforeunload', { cancelable: true }))).toBe(true);
    fireEvent.click(screen.getByRole('button', { name: 'Edit Ben' }));
    expect(screen.getByDisplayValue('Ben')).toBeTruthy();
  });

  it('opens a storefront member from the directory and shows their contact details', async () => {
    const person = { id: 'm1', kind: 'member', name: 'Ada Okafor', email: 'ada@example.test',
      phone: '+2348000000000', unit: null, measurements: {} };
    api.get.mockImplementation(async path => ({ data: path.endsWith('/member/m1') ? person : [person] }));
    show('/backoffice/customers');
    fireEvent.click(await screen.findByRole('link', { name: 'View Ada Okafor' }));
    await screen.findByRole('heading', { name: person.name });
    expect(screen.getByRole('link', { name: person.email }).getAttribute('href')).toBe('mailto:' + person.email);
    expect(screen.getByRole('link', { name: person.phone }).getAttribute('href')).toBe('tel:' + person.phone);
    expect(screen.queryByRole('button', { name: 'Edit customer' })).toBeNull();
    expect(screen.queryByRole('heading', { name: 'Walk-in measurements' })).toBeNull();
  });

  it('keeps shop members read-only and converts walk-in measurements on unit changes', async () => {
    api.get.mockResolvedValue({
      data: [
        {
          id: 'member1',
          kind: 'member',
          name: 'Shopper',
          phone: null,
          email: null,
          measurements: {},
          unit: null,
        },
      ],
    });
    api.post.mockResolvedValue({ data: {} });
    show('/backoffice/customers');
    await screen.findByText('Shopper');
    expect(screen.queryByRole('button', { name: 'Edit Shopper' })).toBeNull();
    fireEvent.click(screen.getByText('New walk-in'));
    fireEvent.change(screen.getByLabelText('Customer name'), { target: { value: 'Ada' } });
    fireEvent.change(screen.getByLabelText('Measurement unit'), { target: { value: 'in' } });
    fireEvent.click(screen.getByText('Add measurement'));
    fireEvent.change(screen.getByLabelText('Measurement 1'), { target: { value: 'Waist' } });
    fireEvent.change(screen.getByLabelText('Value (in)'), { target: { value: '32' } });
    fireEvent.change(screen.getByLabelText('Measurement unit'), { target: { value: 'cm' } });
    expect((screen.getByLabelText('Value (cm)') as HTMLInputElement).value).toBe('81.28');
    fireEvent.click(screen.getByText('Save customer'));
    await waitFor(() =>
      expect(api.post).toHaveBeenCalledWith(
        '/backoffice/customers',
        expect.objectContaining({ name: 'Ada', unit: 'cm', measurements: { Waist: 81.28 } }),
      ),
    );
  });
});
