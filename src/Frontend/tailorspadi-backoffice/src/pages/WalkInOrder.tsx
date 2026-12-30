import { formatMoney } from 'tailorspadi-shared';
import { useState } from 'react';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useFulfillmentChoice, DesignPhotos, type OrderItem, convertLength, measurementDue, useMeasurementSettings, TemplatePicker, shopToday, toProblem, useAuth, type OrderSummary } from 'tailorspadi-shared';
import { useUnsavedChanges } from '../catalog/useUnsavedChanges';
import type { Customer } from './Customers';

function garment(date = '') {
  return { key: crypto.randomUUID(), name: '', price: '', completionDate: date, instructions: '', wearerId: '', fields: '', fabricProvider: 'undecided',
    fabricPrice: '', defer: false, measurementGuide: '', quantity: 1, photos: [] as string[], options: {} as Record<string, string> };
}

export default function WalkInOrder() {
  const choice = useFulfillmentChoice(true);
  const settings = useMeasurementSettings().data;
  const unit = settings?.unit ?? 'in';
  const { api, session } = useAuth();
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const client = useQueryClient();
  const [requestId] = useState(() => crypto.randomUUID());
  const [search, setSearch] = useState('');
  const [walkInId, setWalkInId] = useState(params.get('customer') ?? '');
  const draft: OrderItem[] | undefined = useLocation().state?.draft;
  const [items, setItems] = useState(() => draft?.map(row => ({
    ...garment(), options: row.options, name: row.name, price: row.price ? String(row.price) : '', instructions: row.instructions,
    quantity: row.quantity, fabricProvider: row.fabricProvider, fabricPrice: row.fabricPrice?.toString() ?? '',
    fields: row.requiredMeasurements.join(', '), measurementGuide: row.measurementGuide ?? '', defer: true,
  })) ?? [garment()]);
  const release = useUnsavedChanges(items.some(item => !!(item.quantity !== 1 || item.photos.length || item.name || item.price || item.completionDate || item.instructions || item.wearerId || item.fields || item.fabricProvider !== 'undecided' || item.defer || item.measurementGuide)));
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
      requestId, walkInId, ...choice.input, garments: items.map(item => ({
        name: item.name, quantity: item.quantity, photos: item.photos, options: item.options, completionDate: item.completionDate, instructions: item.instructions, price: Number(item.price),
        wearerId: item.wearerId || null, requiredMeasurements: item.fields.split(',').map(name => name.trim()).filter(Boolean),
        fabricProvider: item.fabricProvider, fabricPrice: item.fabricPrice ? Number(item.fabricPrice) : null,
        defer: item.defer, measurementGuide: item.measurementGuide,
      })),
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
          <button disabled={create.isPending} onClick={() => { setWalkInId(''); choice.reset(); setItems(items.map(item => ({ ...item, wearerId: '', defer: false }))); }}>Change customer</button>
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

      </section>
      <form onSubmit={e => { e.preventDefault(); if (selected) create.mutate(); }}>
        <fieldset disabled={create.isPending}>
          {items.map((item, index) => {
            function update(change: Partial<typeof item>) {
              setItems(current => current.map(row => row.key === item.key ? { ...row, ...change } : row));
            }
            const wearer = selected && selected.wearers?.find(row => row.id === item.wearerId);
            const values = selected ? (wearer && wearer.values) || selected.measurements : {};
            const source = selected && ((wearer && wearer.unit) || selected.unit);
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
              {selected && <>
                <label>Wearer
                  <select value={item.wearerId} onChange={e => update({ wearerId: e.target.value, defer: false })}>
                    <option value="">{selected.name}</option>
                    {selected.wearers?.map(row => <option key={row.id} value={row.id}>{row.wearer} {row.name}</option>)}
                  </select>
                </label>
                <Link className="page-action" to={'/backoffice/customers/walk-in/' + selected.id}>Manage wearers</Link>
                {!item.defer && Object.entries(values).map(([field, value]) =>
                  <span className="order-measure" key={field}>{field} · {convertLength(value, source || unit, unit)} {unit}</span>)}
                {!item.defer && Object.keys(values).length > 0 && measurementDue(wearer ? wearer.confirmedAtUtc : selected.confirmedAtUtc) &&
                  <p>Review or update these measurements in Manage wearers, or provide them later.</p>}
                <label className="studio-check"><input type="checkbox" checked={item.defer} onChange={e => update({ defer: e.target.checked })} />
                  Provide measurements later</label>
              </>}
              <label>Fabric provider
                <select value={item.fabricProvider} onChange={e => update({ fabricProvider: e.target.value, fabricPrice: '' })}>
                  <option value="undecided">Decide later</option><option value="customer">Customer</option><option value="tailor">Tailor</option>
                </select>
              </label>
              {item.fabricProvider === 'tailor' && <label>Fabric portion (₦, optional)
                <input type="number" min="0" step=".01" max={item.price} value={item.fabricPrice} onChange={e => update({ fabricPrice: e.target.value })} />
              </label>}
              <details><summary>Measurement requirements</summary>
                <TemplatePicker settings={settings} apply={template => update({ fields: template.fields.join(', '), measurementGuide: template.guide ?? '' })} />
                <label>Required fields, separated by commas
                  <input value={item.fields} placeholder="Chest, Waist" onChange={e => update({ fields: e.target.value })} />
                </label>
                <label>Measurement instructions (optional)
                  <textarea maxLength={1000} value={item.measurementGuide} onChange={e => update({ measurementGuide: e.target.value })} />
                </label>
              </details>
              {Object.entries(item.options).map(([name, value]) => <label key={name}>{name}
                <input value={value} required maxLength={160} onChange={e => update({ options: { ...item.options, [name]: e.target.value } })} />
              </label>)}
              <label>Quantity<input type="number" min="1" max="200" required value={item.quantity || ''}
                onChange={e => update({ quantity: Number(e.target.value) })} /></label>
              <DesignPhotos photos={item.photos} change={photos => update({ photos })}
                limit={3 - items.filter(row => row !== item).reduce((sum, row) => sum + row.photos.length, 0)} />
              <label>Sewing instructions (optional)<textarea maxLength={1000} value={item.instructions}
                onChange={e => update({ instructions: e.target.value })} /></label>
            </section>;
          })}
          <button type="button" disabled={items.length >= 200} onClick={() => setItems([...items, garment(items[0].completionDate)])}>
            Add another garment
          </button>
          <div className="order-panel">
            {choice.fields}
            <strong>Total · {formatMoney(items.reduce((total, item) => total + Number(item.price) * item.quantity, 0))}</strong>
            <p>Walk-in orders are accepted immediately.</p>
            {create.isError && <p role="alert">{toProblem(create.error).title}</p>}
            <button className="studio-primary" disabled={!choice.ready || !selected}>{create.isPending ? 'Creating...' : 'Create order'}</button>
          </div>
        </fieldset>
      </form>
    </section>
  );
}
