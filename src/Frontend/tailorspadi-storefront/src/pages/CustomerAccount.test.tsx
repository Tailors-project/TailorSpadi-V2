import { MemoryRouter } from 'react-router-dom';
// @vitest-environment jsdom
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import type { ReactElement } from 'react';
import { afterEach, expect, it, vi } from 'vitest';
import { CustomerAccount } from './CustomerAccount';
import { MeasurementEditor, measurementPath } from './Measurements';

const api = vi.hoisted(() => ({ get: vi.fn(), put: vi.fn(), delete: vi.fn() }));
vi.mock('tailorspadi-shared', async (load) => ({
  ...(await load<typeof import('tailorspadi-shared')>()),
  PersonalProfile: () => null,
  useAuth: () => ({ api, session: { user: { id: 'shopper' } } }),
}));

const first = { id: 'a', name: 'Shirts', unit: 'cm' as const, values: { chest: 95 } };
const second = { id: 'b', name: 'Trousers', unit: 'in' as const, values: { Waist: 32 } };

function renderPage(page: ReactElement) {
  api.get.mockImplementation(async (path: string) => ({
    data: path === measurementPath ? [first, second] : path === '/customer/addresses' ? [] : null,
  }));
  render(<QueryClientProvider client={new QueryClient()}><MemoryRouter>{page}</MemoryRouter></QueryClientProvider>);
}

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

it('preserves original centimetres after repeated display changes and a label edit', async () => {
  api.put.mockResolvedValue({ data: first });
  renderPage(<MeasurementEditor profile={first} onCancel={vi.fn()} onSave={vi.fn()} />);
  for (const unit of ['in', 'cm', 'in']) fireEvent.change(screen.getByLabelText('Measurement unit'), { target: { value: unit } });
  fireEvent.change(screen.getByLabelText('Profile name'), { target: { value: 'Formal' } });
  fireEvent.click(screen.getByRole('button', { name: 'Save profile' }));
  await waitFor(() => expect(api.put).toHaveBeenCalledWith(measurementPath + '/a', expect.objectContaining({
    name: 'Formal', unit: 'cm', values: { chest: 95 },
  })));
});

it('loads the selected profile when switching directly between editors', async () => {
  api.put.mockResolvedValue({ data: second });
  renderPage(<CustomerAccount />);
  fireEvent.click(await screen.findByRole('button', { name: 'Edit Shirts' }));
  expect(document.activeElement).toBe(screen.getByLabelText('Profile name'));
  fireEvent.change(screen.getByLabelText('Length (cm)'), { target: { value: '99' } });
  fireEvent.click(screen.getByRole('button', { name: 'Edit Trousers' }));
  expect(screen.getByDisplayValue('Trousers')).toBeTruthy();
  expect(screen.getByDisplayValue('Waist')).toBeTruthy();
  expect((screen.getByLabelText('Length (in)') as HTMLInputElement).value).toBe('32');
  fireEvent.click(screen.getByRole('button', { name: 'Save profile' }));
  await waitFor(() => expect(screen.queryByLabelText('Profile name')).toBeNull());
  expect(api.put).toHaveBeenCalledWith(measurementPath + '/b', {
    name: 'Trousers', unit: 'in', values: { Waist: 32 },
  });
});

it('shows empty account sections and focuses the address editor on opening', async () => {
  api.get.mockImplementation(async () => ({ data: [] }));
  render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><CustomerAccount /></MemoryRouter></QueryClientProvider>);
  expect(screen.getByText('Loading addresses…')).toBeTruthy();
  expect(await screen.findByText('No saved addresses yet.')).toBeTruthy();
  expect(screen.getByText('No saved measurement profiles yet.')).toBeTruthy();
  fireEvent.click(screen.getByRole('button', { name: 'Add address' }));
  expect(document.activeElement).toBe(screen.getByLabelText('Address name'));
});

it('closes the editor when the open profile is removed', async () => {
  vi.spyOn(window, 'confirm').mockReturnValue(true);
  api.delete.mockResolvedValue({});
  renderPage(<CustomerAccount />);
  fireEvent.click(await screen.findByRole('button', { name: 'Edit Shirts' }));
  fireEvent.click(screen.getByRole('button', { name: 'Remove Shirts' }));
  await waitFor(() => expect(screen.queryByLabelText('Profile name')).toBeNull());
  expect(api.delete).toHaveBeenCalledWith(measurementPath + '/a');
});

it('locks required measurements regardless of casing but lets shoppers correct a duplicate row', () => {
  renderPage(<MeasurementEditor profile={first} required={['Chest']} onCancel={vi.fn()} onSave={vi.fn()} />);
  fireEvent.click(screen.getByRole('button', { name: 'Add a measurement' }));
  const [required, extra] = screen.getAllByLabelText<HTMLInputElement>('Measurement name');
  expect(required.readOnly).toBe(true);
  fireEvent.change(extra, { target: { value: 'Chest' } });
  expect(extra.readOnly).toBe(false);
  fireEvent.click(screen.getByRole('button', { name: 'Remove measurement 2' }));
  expect(screen.getAllByLabelText('Measurement name')).toHaveLength(1);
});
