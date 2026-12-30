// @vitest-environment jsdom
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, expect, it, vi } from 'vitest';
import Tasks, { workload } from './Tasks';

const get = vi.hoisted(() => vi.fn());
vi.mock('tailorspadi-shared', () => ({
  useAuth: () => ({ api: { get } }), useBusinessAccess: () => () => false,
  useAccessKey: () => 'Cutter', DesignPhotos: () => null,
}));
afterEach(() => { cleanup(); vi.resetAllMocks(); });

const task = {
  orderId: 'order', orderNumber: 'Order', stage: 'Cutting', revision: 1, garment: 0, number: 'A',
  primary: 'worker', priority: 'Normal', due: '2026-01-01', status: 'Available',
  canRequest: true, canComplete: true, canOverlap: false, issues: [], history: [],
};
const today = '2026-01-02';
const garment = { name: 'Suit', options: {}, measurements: {} };

it('counts each active primary and assistant assignment once including blocked work', () => {
  const person = { id: 'worker', name: 'Ada', roles: [], active: true, skills: '', stages: [], assists: [] };
  const tasks = [task, { ...task, status: 'Blocked', primary: 'other', assistants: ['worker'], due: today },
    { ...task, result: 'Completed' }, { ...task, result: 'Skipped' }];
  expect(workload(tasks, person, today)).toMatchObject({ total: 2, primary: 1, assisting: 1, overdue: 1, due: 1, blocked: 1 });
});

it('orders tasks by deadline group then priority and preserves notes across an order revision', async () => {
  const data = { today, people: [], reports: [], garments: { A: garment, B: garment, C: garment },
    tasks: [task, { ...task, number: 'B', priority: 'Urgent' }, { ...task, number: 'C', due: today, priority: 'Urgent' }] };
  const client = new QueryClient();
  get.mockResolvedValue({ data });
  render(<MemoryRouter><QueryClientProvider client={client}><Tasks /></QueryClientProvider></MemoryRouter>);
  const cards = await screen.findAllByRole('article');
  expect(cards[0].textContent).toContain('Urgent');
  expect(cards[1].textContent).toContain('Overdue');
  expect(cards[2].textContent).toContain('Due Today');
  fireEvent.click(screen.getAllByText('Details and actions')[0]);
  fireEvent.change(screen.getAllByLabelText('Production note or reason')[0], { target: { value: 'Check the lining' } });
  get.mockResolvedValue({ data: { ...data, tasks: data.tasks.map(row => ({ ...row, revision: 2 })) } });
  await client.invalidateQueries({ queryKey: ['work'] });
  await screen.findByText('Reload task');
  expect(screen.getByDisplayValue('Check the lining')).toBeDefined();
  fireEvent.click(screen.getByText('Due Today (1)'));
  expect(screen.getByDisplayValue('Check the lining')).toBeDefined();
  fireEvent.click(screen.getByText('Reload task'));
  expect(screen.getAllByRole('article')).toHaveLength(1);
});
