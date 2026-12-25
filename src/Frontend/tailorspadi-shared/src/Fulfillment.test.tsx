// @vitest-environment jsdom
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import Fulfillment from './Fulfillment';
import { useFulfillmentChoice } from './FulfillmentOptions';
import type { OrderDetails } from './Orders';

const api = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn() }));
vi.mock('./AuthProvider', () => ({ useAuth: () => ({ api, session: { user: { id: 'buyer' } } }) }));
afterEach(() => { cleanup(); vi.resetAllMocks(); });

function Choice() {
  const choice = useFulfillmentChoice(false);
  return <>{choice.fields}<button disabled={!choice.ready}>Continue</button></>;
}

it('limits delivery-only shops to delivery and copies a saved address into the order', async () => {
  api.get.mockImplementation(async (path: string) => ({ data: path.endsWith('addresses')
    ? [{ id: '1', label: 'Home', line1: 'Park Road', city: 'Ikeja', state: 'Lagos', country: 'Nigeria' }]
    : { delivery: true, pickup: false } }));
  render(<QueryClientProvider client={new QueryClient()}><Choice /></QueryClientProvider>);
  await screen.findByText('Delivery only');
  expect(screen.queryByLabelText(/Receive garments by/)).toBeNull();
  const submit = screen.getByRole<HTMLButtonElement>('button', { name: 'Continue' });
  expect(submit.disabled).toBe(true);
  const address = 'Park Road, Ikeja, Lagos, Nigeria';
  fireEvent.change(await screen.findByRole('combobox'), { target: { value: address } });
  expect(screen.getByDisplayValue(address)).toBeTruthy();
  expect(submit.disabled).toBe(false);
});

it('requires a collector and sends the outstanding balance with a third-party pickup', async () => {
  const details = {
    revision: 5, order: { id: 'one', status: 'Accepted' }, items: [{ name: 'Gown' }],
    garments: [{ itemIndex: 0, stage: 'Ready for collection' }],
    fulfillment: { pickup: true, method: 'Pickup', attempts: [] }, payments: { order: { balance: { outstanding: 1500 } } },
  } as unknown as OrderDetails;
  api.post.mockResolvedValue({});
  render(<QueryClientProvider client={new QueryClient()}><Fulfillment details={details} management report={vi.fn()} /></QueryClientProvider>);
  fireEvent.click(screen.getByLabelText(/Collect garment 1/));
  fireEvent.click(screen.getByLabelText(/Someone else/));
  fireEvent.click(screen.getByLabelText(/I confirm collection/));
  const button = screen.getByRole('button', { name: 'Confirm collection' });
  fireEvent.click(button);
  expect(api.post).not.toHaveBeenCalled();
  fireEvent.change(screen.getByLabelText('Collector name'), { target: { value: 'Jane' } });
  fireEvent.click(button);
  await waitFor(() => expect(api.post).toHaveBeenCalledWith('/backoffice/orders/one/fulfillment',
    expect.objectContaining({ action: 'Collect', garments: [0], acknowledgedBalance: 1500, collector: 'Jane', thirdParty: true })));
});
