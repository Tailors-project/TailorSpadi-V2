// @vitest-environment jsdom
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import Training from './Training';

const api = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn() }));
vi.mock('tailorspadi-shared', () => ({ useAuth: () => ({ api }) }));
afterEach(() => { cleanup(); vi.resetAllMocks(); });

function open(owner: boolean) {
  const client = new QueryClient();
  const learner = {
    id: 'job', revision: 'one', name: 'Ada', staffId: 'S-1', supervising: true,
    training: { status: 'Active', tasks: [], notes: [], start: '2025-01-01', expected: '2026-01-01' },
  };
  const data = { owner, learners: [learner], supervisors: [] };
  api.get.mockResolvedValue({ data });
  render(<QueryClientProvider client={client}>
    <Training roles={['Learner', 'Cutter']} reload={vi.fn()} />
  </QueryClientProvider>);
  return { client, data, learner };
}

it('keeps an unsaved assessment visible when another user changes the record', async () => {
  const { client, data, learner } = open(true);
  const assessment = await screen.findByLabelText('Final assessment');
  fireEvent.change(assessment, { target: { value: 'Good finishing' } });
  api.get.mockResolvedValue({ data: { ...data, learners: [{ ...learner, revision: 'two' }] } });
  await client.invalidateQueries({ queryKey: ['training'] });
  const reload = await screen.findByText('Reload training record');
  expect(screen.getByDisplayValue('Good finishing')).toBe(assessment);
  expect(assessment.matches(':disabled')).toBe(true);
  fireEvent.click(reload);
  expect(screen.queryByDisplayValue('Good finishing')).toBeNull();
  expect(screen.getByText('Complete and release')).toBeDefined();
  expect(screen.queryByLabelText('Learner')).toBeNull();
});

it('allows an assigned supervisor to recommend completion without owner actions', async () => {
  open(false);
  await screen.findByText('Recommend completion');
  expect(screen.queryByText('Complete and offer employment')).toBeNull();
  expect(screen.queryByText('Complete and release')).toBeNull();
  expect(screen.queryByLabelText('Primary supervisor')).toBeNull();
});
