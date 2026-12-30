// @vitest-environment jsdom
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, expect, it, vi } from 'vitest';
import { BusinessAccess } from 'tailorspadi-shared';
import { StudioSidebar } from './StudioSidebar';

const get = vi.hoisted(() => vi.fn());
vi.mock('tailorspadi-shared', async load => ({
  ...(await load<typeof import('tailorspadi-shared')>()),
  useAuth: () => ({ api: { get }, session: { role: 'TenantStaff', user: { id: 'member' } } }),
  useTenant: () => ({ name: 'Studio' }),
}));
vi.mock('../catalog/catalog', () => ({ shopHref: () => '/' }));
afterEach(() => { cleanup(); vi.clearAllMocks(); });

it.each([['employee', 'ViewOrders'], ['learner', 'MyTraining']])(
  'keeps excluded features and owner billing actions hidden from a %s', (_, action) => {
    render(<QueryClientProvider client={new QueryClient()}>
      <MemoryRouter><BusinessAccess.Provider value={[action]}>
        <StudioSidebar />
      </BusinessAccess.Provider></MemoryRouter>
    </QueryClientProvider>);
    expect(screen.getByText(action === 'MyTraining' ? 'Staff' : 'Orders')).toBeTruthy();
    for (const label of ['Reports', 'Custom Roles', 'Upgrade plan', 'Subscription', 'Contact Support']) {
      expect(screen.queryByText(label)).toBeNull();
    }
    expect(get).not.toHaveBeenCalled();
  },
);
