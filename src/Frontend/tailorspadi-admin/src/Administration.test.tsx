// @vitest-environment jsdom
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, expect, it, vi } from 'vitest';
import { Accounts, AcceptInvitation } from './Accounts';
import { Dashboard } from './Directory';

const get = vi.hoisted(() => vi.fn());
vi.mock('tailorspadi-shared', () => ({
  useAuth: () => ({ api: { get } }),
  StyleForm: ({ children }: { children: React.ReactNode }) => children,
}));
afterEach(() => { cleanup(); vi.resetAllMocks(); });

it('shows no password form for a missing invitation token', () => {
  render(<QueryClientProvider client={new QueryClient()}>
    <MemoryRouter><AcceptInvitation /></MemoryRouter>
  </QueryClientProvider>);
  expect(screen.getByRole('alert').textContent).toContain('invitation link');
  expect(screen.queryByLabelText('New password')).toBeNull();
});

it('keeps archived accounts visible without offering self-deactivation or restoring archived admins', async () => {
  get.mockResolvedValue({ data: { invitations: [], accounts: [
    { id: 'one', email: 'owner@example.test', status: 'Active', self: true, role: 'Super' },
    { id: 'two', email: 'old@example.test', status: 'Archived', self: false, role: 'Operations' },
  ] } });
  render(<QueryClientProvider client={new QueryClient()}><Accounts /></QueryClientProvider>);
  await screen.findByText('old@example.test');
  expect(screen.queryByText('Deactivate')).toBeNull();
  expect(screen.queryByText('Reactivate')).toBeNull();
  expect(screen.queryByText('Archive')).toBeNull();
  expect(screen.getAllByText('Save role')).toHaveLength(1);
});

it('omits restricted sections and distinguishes missing storage figures from zero usage', () => {
  const data = { role: 'Subscription', businesses: { active: 0 } };
  const { rerender } = render(<Dashboard data={data} />);
  expect(screen.getByText('0')).toBeTruthy();
  expect(screen.queryByText('Platform usage')).toBeNull();
  expect(screen.queryByText('Recent administrator activity')).toBeNull();
  rerender(<Dashboard data={{ ...data, role: 'Operations', usage: { storageBytes: null } }} />);
  expect(screen.getByText('Unavailable')).toBeTruthy();
});
