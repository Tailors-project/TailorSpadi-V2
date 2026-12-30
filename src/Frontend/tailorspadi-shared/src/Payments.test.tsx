// @vitest-environment jsdom
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { BusinessAccess } from './businessAccess';
import type { OrderDetails } from './Orders';
import Payments from './Payments';
import { configureTimeZone } from './regional';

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

it.each([['UTC', '31/12/2030'], ['Africa/Lagos', '01/01/2031']])(
  'prints the same manual payment in the platform zone %s', async (zone, date) => {
    configureTimeZone(zone);
    try {
      const print = vi.spyOn(window, 'print').mockImplementation(() => {});
      const time = '2030-12-31T23:30:00Z';
      const entry = { id: 'entry', amount: 15000, method: 'Cash', receivedAtUtc: time, recordedAtUtc: time, canCorrect: false };
      const balance = { status: 'Paid', total: 15000, paid: 15000, outstanding: 0, excess: 0, deposit: 0, depositRemaining: 0 };
      get.mockResolvedValue({ data: { ...entry, business: 'Studio', customer: 'Ada', number: '001' } });
      render(<QueryClientProvider client={new QueryClient()}>
        <BusinessAccess.Provider value={['ViewBalances', 'PrintReceipts']}>
          <Payments details={{ order: { id: 'order' } } as OrderDetails} management
            account={{ history: [entry], balance }} report={vi.fn()} />
        </BusinessAccess.Provider>
      </QueryClientProvider>);
      fireEvent.click(screen.getByText('Payment history'));
      fireEvent.click(screen.getByText('Print receipt'));
      await waitFor(() => expect(print).toHaveBeenCalledOnce());
      const receipt = document.querySelector('.payment-receipt')?.textContent;
      expect(receipt).toContain(date);
      expect(receipt).toContain(zone);
      expect(receipt).toContain('₦15,000.00');
      expect(entry.receivedAtUtc).toBe(time);
    } finally {
      configureTimeZone('Africa/Lagos');
    }
  },
);
