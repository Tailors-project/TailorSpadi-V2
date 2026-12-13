// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import type { ReactElement } from 'react';
import type { PublicStyle } from 'tailorspadi-shared';
import { MeasurementEditor, convertLength } from './Measurements';
import { StyleGrid } from './Catalog';
import { StyleDetail } from './StyleDetail';
import { customerDestination } from './customerDestination';

const { api, add } = vi.hoisted(() => ({
  api: { get: vi.fn(), put: vi.fn() },
  add: vi.fn(),
}));
vi.mock('tailorspadi-shared', async (load) => ({
  ...await load<typeof import('tailorspadi-shared')>(),
  useAuth: () => ({ api, session: null }),
  useTenant: () => ({ name: 'Abeni Atelier', whatsApp: '', phone: '' }),
}));
vi.mock('./CartProvider', () => ({ useCart: () => ({ change: add, busy: false }) }));

const style: PublicStyle = {
  id: 's1', slug: 'linen-shirt', publishedAtUtc: '2026-12-01', featuredOrder: null, orderable: true,
  details: {
    name: 'Linen shirt', description: '', categoryId: null, price: 12000, previousPrice: null,
    currency: 'NGN', productionDays: 4, available: true, photos: [], requiredMeasurements: ['Chest'],
    options: [{ name: 'Color', values: [
      { name: 'Navy', available: false, photoId: null }, { name: 'Cream', available: true, photoId: null },
    ] }],
  },
};

function renderWithClient(element: ReactElement) {
  return render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{element}</QueryClientProvider>);
}

afterEach(cleanup);
beforeEach(() => {
  vi.clearAllMocks();
  vi.stubGlobal('scrollTo', vi.fn());
});

describe('garment selection', () => {
  it('browses a card by arrow or horizontal swipe and wraps to the cover', () => {
    const photos = ['Front', 'Back'].map(alt => ({ id: alt, alt, cropX: 50, cropY: 50 }));
    render(<MemoryRouter><StyleGrid items={[{ ...style, details: { ...style.details, photos } }]} /></MemoryRouter>);
    fireEvent.click(screen.getByRole('button', { name: 'Previous photo of Linen shirt' }));
    expect(screen.getByText('2 / 2')).toBeTruthy();
    const link = screen.getByRole('link', { name: 'View Linen shirt' });
    fireEvent.touchStart(link, { touches: [{ clientX: 120, clientY: 15 }] });
    fireEvent.touchEnd(link, { changedTouches: [{ clientX: 40, clientY: 18 }] });
    expect(screen.getByAltText('Front')).toBeTruthy();
    expect(screen.getByText('1 / 2')).toBeTruthy();
  });

  it('preserves the intent of a sold-out shared color and lets a guest add its replacement', async () => {
    api.get.mockResolvedValue({ data: style });
    renderWithClient(<MemoryRouter initialEntries={['/styles/linen-shirt?color=Navy']}><Routes>
      <Route path="/styles/:slug" element={<StyleDetail />} />
    </Routes></MemoryRouter>);
    expect(await screen.findByText('Navy is currently unavailable.')).toBeTruthy();
    const addButton = screen.getByRole('button', { name: 'Add to cart' }) as HTMLButtonElement;
    expect(addButton.disabled).toBe(true);
    fireEvent.click(screen.getByRole('button', { name: 'Cream' }));
    fireEvent.click(addButton);
    await screen.findByRole('link', { name: 'View cart' });
    expect(add).toHaveBeenCalledWith({ method: 'post', path: '', body: { styleId: 's1', options: { Color: 'Cream' }, quantity: 1 } });
    expect(screen.getByRole('heading', { name: 'Linen shirt' })).toBeTruthy();
  });

  it('restores only a local cart item after login', () => {
    expect(customerDestination('?returnTo=%2Fcart%3Fitem%3Dabc-123')).toBe('/cart?item=abc-123');
    expect(customerDestination('?returnTo=https://elsewhere.example')).toBe('/customer');
    expect(customerDestination('?returnTo=//elsewhere.example')).toBe('/customer');
  });
});

describe('measurement profiles', () => {
  it('converts physical lengths in both directions', () => {
    expect(convertLength(32, 'in', 'cm')).toBe(81.28);
    expect(convertLength(81.28, 'cm', 'in')).toBe(32);
  });

  it('asks only for missing lengths and preserves fields already saved, including different capitalization', async () => {
    const profile = { id: 'p1', name: 'Everyday', unit: 'cm' as const, values: { chest: 100, Waist: 81.28 } };
    const saved = vi.fn();
    api.put.mockResolvedValue({ data: profile });
    renderWithClient(<MeasurementEditor profile={profile} required={['Chest', 'Sleeve']} missingOnly onSave={saved} onCancel={vi.fn()} />);
    expect(screen.getAllByLabelText('Measurement name')).toHaveLength(1);
    expect((screen.getByLabelText('Measurement name') as HTMLInputElement).value).toBe('Sleeve');
    fireEvent.change(screen.getByLabelText('Length (cm)'), { target: { value: '60' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save profile' }));
    await waitFor(() => expect(saved).toHaveBeenCalled());
    expect(api.put).toHaveBeenCalledWith('/customer/measurements/p1', {
      name: 'Everyday', unit: 'cm', values: { chest: 100, Waist: 81.28, Sleeve: 60 },
    });
  });
});
