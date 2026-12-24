import { useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { shopToday, toProblem, useAuth, type OrderSummary } from 'tailorspadi-shared';
import { useUnsavedChanges } from '../catalog/useUnsavedChanges';
import type { Customer } from './Customers';

function garment(date = '') {
  return { key: crypto.randomUUID(), name: '', price: '', completionDate: date, instructions: '' };
}

export default function WalkInOrder() {
  const { api, session } = useAuth();
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const client = useQueryClient();
  const [requestId] = useState(() => crypto.randomUUID());
  const [search, setSearch] = useState('');
  const [walkInId, setWalkInId] = useState(params.get('customer') ?? '');
  const [items, setItems] = useState(() => [garment()]);
  const release = useUnsavedChanges(items.some(item => !!(item.name || item.price || item.completionDate || item.instructions)));
  const customers = useQuery({
    queryKey: ['backoffice', 'customers', 'walk-in', session?.user.id, walkInId, search],
    queryFn: async ({ signal }) => {
      if (walkInId) {
        const response = await api.get<Customer>('/backoffice/customers/walk-in/' + encodeURIComponent(walkInId), { signal });
        return [response.data];
      }
      const response = await api.get<Customer[]>('/backoffice/customers', { params: { search }, signal });
      return response.data.filter(customer => customer.kind === 'walk-in');
    },
  });
  const create = useMutation({
    mutationFn: async () => (await api.post<OrderSummary>('/backoffice/orders', {
      requestId, walkInId, garments: items.map(({ name, completionDate, instructions, price }) =>
        ({ name, completionDate, instructions, price: Number(price) })),
    })).data,
    onSuccess: order => {
      release();
      void client.invalidateQueries({ queryKey: ['orders'] });
      navigate('/backoffice/orders/' + order.id, { replace: true });
    },
  });
  const selected = walkInId && customers.data?.[0];
  return (
    <section className="order-page">
      <Link className="page-action page-back" to="/backoffice/orders">Back to orders</Link>
      <h1>New walk-in order</h1>
      <section className="order-panel">
        <h2>Customer</h2>
        {walkInId ? <div className="order-heading">
          {selected && <strong>{selected.name} {selected.phone}</strong>}
          <button disabled={create.isPending} onClick={() => setWalkInId('')}>Change customer</button>
        </div> : <>
          <label>Search walk-ins<input type="search" value={search} placeholder="Name or phone" maxLength={160}
            onChange={e => setSearch(e.target.value)} /></label>
          {customers.data?.map(customer =>
            <button key={customer.id} onClick={() => setWalkInId(customer.id)}>{customer.name} {customer.phone}</button>)}
          {customers.data?.length === 0 && <p>No matching walk-ins.</p>}
          <Link className="page-action" to="/backoffice/customers">Manage customers</Link>
        </>}
        {customers.isLoading && <p role="status">Loading customers...</p>}
        {customers.isError && <p role="alert">{toProblem(customers.error).title} <button onClick={() => void customers.refetch()}>Retry</button></p>}
        {selected && Object.entries(selected.measurements).map(([field, value]) =>
          <span className="order-measure" key={field}>{field} · {value} {selected.unit}</span>)}
      </section>
      <form onSubmit={e => { e.preventDefault(); if (selected) create.mutate(); }}>
        <fieldset disabled={create.isPending}>
          {items.map((item, index) => {
            function update(change: Partial<typeof item>) {
              setItems(items.map(row => row.key === item.key ? { ...row, ...change } : row));
            }
            return <section className="order-panel" key={item.key} aria-labelledby={item.key}>
              <div className="order-heading">
                <h2 id={item.key}>Garment {index + 1}</h2>
                {items.length > 1 && <button type="button" onClick={() => setItems(items.filter(row => row.key !== item.key))}>
                  Remove garment {index + 1}
                </button>}
              </div>
              <label>Garment name<input required maxLength={160} placeholder="e.g. Linen shirt" value={item.name}
                onChange={e => update({ name: e.target.value })} /></label>
              <div className="studio-fields">
                <label>Price (₦)<input type="number" inputMode="decimal" min="0.01" step="0.01" required value={item.price}
                  onChange={e => update({ price: e.target.value })} /></label>
                <label>Completion date<input type="date" min={shopToday()} required value={item.completionDate}
                  onChange={e => update({ completionDate: e.target.value })} /></label>
              </div>
              {index === 0 && items.length > 1 && <button type="button" disabled={!item.completionDate}
                onClick={() => setItems(items.map(row => ({ ...row, completionDate: item.completionDate })))}>
                Apply date to all garments
              </button>}
              <label>Sewing instructions (optional)<textarea maxLength={1000} value={item.instructions}
                onChange={e => update({ instructions: e.target.value })} /></label>
            </section>;
          })}
          <button type="button" disabled={items.length >= 200} onClick={() => setItems([...items, garment(items[0].completionDate)])}>
            Add another garment
          </button>
          <div className="order-panel">
            <strong>Total · ₦{items.reduce((total, item) => total + Number(item.price), 0).toLocaleString('en-NG', { maximumFractionDigits: 2 })}</strong>
            <p>Walk-in orders are accepted immediately.</p>
            {create.isError && <p role="alert">{toProblem(create.error).title}</p>}
            <button className="studio-primary" disabled={!selected}>{create.isPending ? 'Creating...' : 'Create order'}</button>
          </div>
        </fieldset>
      </form>
    </section>
  );
}
