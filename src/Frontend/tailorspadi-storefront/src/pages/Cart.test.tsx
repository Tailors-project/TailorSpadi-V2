// @vitest-environment jsdom
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes, Link } from 'react-router-dom';
import { afterEach, expect, it, vi } from 'vitest';
import { CartProvider } from './CartProvider';
import { CartPage } from './Cart';
import { ProfilePicker } from './Measurements';

const api = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn(), put: vi.fn() }));
let owner = 'shopper';
vi.mock('tailorspadi-shared', async load => ({
  ...(await load<typeof import('tailorspadi-shared')>()),
  useAuth: () => ({ api, session: { user: { id: owner } } }),
  useTenant: () => ({ name: 'Studio' }),
}));

afterEach(() => {
  cleanup();
  vi.resetAllMocks();
  owner = 'shopper';
});

it('keeps drafts when browsing styles and drops them when the shopper changes', async () => {
  const cart = { data: { items: [{
    id: 'line', styleName: 'Dress', options: {}, quantity: 1, requiredMeasurements: [],
    instructions: '', currentPrice: 10, isAvailable: true,
  }], total: 10, currency: 'NGN' } };
  api.get.mockResolvedValue(cart);
  api.post.mockResolvedValue(cart);
  const client = new QueryClient();
  const shop = () => (
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/cart']}>
        <CartProvider>
          <Routes>
            <Route path="/cart" element={<CartPage />} />
            <Route path="/styles" element={<Link to="/cart">Return</Link>} />
          </Routes>
        </CartProvider>
      </MemoryRouter>
    </QueryClientProvider>
  );
  const { rerender } = render(shop());
  fireEvent.change(await screen.findByRole('textbox'), { target: { value: 'Long sleeves' } });
  fireEvent.click(screen.getByText('Browse styles'));
  fireEvent.click(screen.getByText('Return'));
  expect(screen.getByDisplayValue('Long sleeves')).toBeTruthy();
  owner = 'another';
  rerender(shop());
  expect((await screen.findByRole<HTMLTextAreaElement>('textbox')).value).toBe('');
});

it('clears a garment profile and skips the missing fields editor when assignment fails', async () => {
  const onSelect = vi.fn().mockResolvedValue(false);
  api.get.mockResolvedValue({ data: [
    { id: 'a', name: 'First', values: { Chest: 90 } },
    { id: 'b', name: 'Second', values: {} },
  ] });
  render(<QueryClientProvider client={new QueryClient()}>
    <ProfilePicker selected="a" required={['Chest']} busy={false} onSelect={onSelect} />
  </QueryClientProvider>);
  await screen.findByText('Second');
  const select = screen.getByRole('combobox');
  fireEvent.change(select, { target: { value: '' } });
  expect(onSelect).toHaveBeenCalledWith(null);
  fireEvent.change(select, { target: { value: 'b' } });
  await waitFor(() => expect(onSelect).toHaveBeenCalledWith('b'));
  expect(screen.queryByLabelText('Profile name')).toBeNull();
});
