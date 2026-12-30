// @vitest-environment jsdom
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, expect, it, vi } from 'vitest';
import Dashboard from './Dashboard';

const get = vi.hoisted(() => vi.fn());
vi.mock('tailorspadi-shared', () => ({
  useAuth: () => ({ api: { get } }), useBusinessAccess: () => () => true,
  useAccessKey: () => 'owner', shopToday: () => '2026-01-01', price: String, dateLabel: String, formatBusinessTime: String,
  toProblem: (error: unknown) => error,
}));
afterEach(() => { cleanup(); sessionStorage.clear(); vi.resetAllMocks(); });

function openDashboard() {
  render(<QueryClientProvider client={new QueryClient()}>
    <MemoryRouter><Dashboard /></MemoryRouter>
  </QueryClientProvider>);
}

const data = { from: '2026-01-01', to: '2026-01-01', tracking: false, team: false, figures: { value: 5000 }, rows: [] };

it('keeps the period across visits and hides payment and team actions for a solo shop with tracking off', async () => {
  get.mockResolvedValue({ data });
  openDashboard();
  await screen.findByText('Total order value');
  expect(screen.queryByText('Record payment')).toBeNull();
  expect(screen.queryByText('Assign work')).toBeNull();
  fireEvent.change(screen.getByLabelText('Dashboard period'), { target: { value: 'week' } });
  fireEvent.click(await screen.findByText('Total order value'));
  fireEvent.click(await screen.findByText(/Back to dashboard/));
  cleanup();
  openDashboard();
  await screen.findByText('Total order value');
  expect(get.mock.lastCall?.[1].params.period).toBe('week');
});

it('retains the last successful response during outages and clears it on revoked access', async () => {
  get.mockResolvedValueOnce({ data }).mockRejectedValueOnce({ status: 503, title: 'Offline' })
    .mockRejectedValueOnce({ status: 403, title: 'Forbidden' });
  openDashboard();
  await screen.findByText('5000');
  fireEvent.click(screen.getByText('Refresh'));
  await screen.findByText(/Offline/);
  expect(screen.getByText('5000')).toBeTruthy();
  fireEvent.click(screen.getByText('Refresh'));
  await screen.findByText('Forbidden');
  expect(screen.queryByText('5000')).toBeNull();
});
