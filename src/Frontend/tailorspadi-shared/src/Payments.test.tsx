// @vitest-environment jsdom
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { BusinessAccess } from './businessAccess';
import type { OrderDetails } from './Orders';
import Payments from './Payments';

const get = vi.hoisted(() => vi.fn());
vi.mock('./AuthProvider', () => ({ useAuth: () => ({ api: { get } }) }));
afterEach(() => { cleanup(); vi.restoreAllMocks(); });

it('discards a late receipt when the employee has left the order', async () => {
  const client = new QueryClient();
  const print = vi.spyOn(window, 'print').mockImplementation(() => {});
  let finish!: (response: unknown) => void;
  get.mockReturnValue(new Promise(resolve => { finish = resolve; }));
  const time = '2026-10-01T12:00:00Z';
  const entry = { id: 'entry', amount: 10, method: 'Cash', receivedAtUtc: time, recordedAtUtc: time, canCorrect: false };
  const balance = { status: 'Paid', total: 10, paid: 10, outstanding: 0, excess: 0, deposit: 0, depositRemaining: 0 };
  const view = render(<QueryClientProvider client={client}>
    <BusinessAccess.Provider value={['ViewBalances', 'PrintReceipts']}>
      <Payments details={{ order: { id: 'order' } } as OrderDetails} management
        account={{ history: [entry], balance }} report={vi.fn()} />
    </BusinessAccess.Provider>
  </QueryClientProvider>);
  fireEvent.click(screen.getByText('Payment history'));
  fireEvent.click(screen.getByText('Print receipt'));
  await waitFor(() => expect(get).toHaveBeenCalledWith('/backoffice/orders/order/payments/entry/receipt'));
  view.unmount();
  finish({ data: entry });
  await waitFor(() => expect(client.isMutating()).toBe(0));
  expect(print).not.toHaveBeenCalled();
});
