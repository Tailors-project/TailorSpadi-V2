import { Link, useParams } from 'react-router-dom';
import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useForm } from 'react-hook-form';
import { useAuth } from 'tailorspadi-shared';
import { problemText } from '../catalog/catalog';
import { useUnsavedChanges } from '../catalog/useUnsavedChanges';

export interface Customer {
  id: string;
  name: string;
  email: string | null;
  phone: string | null;
  kind: 'member' | 'walk-in';
  unit: 'cm' | 'in' | null;
  measurements: Record<string, number>;
}
const customersPath = '/backoffice/customers';

function WalkInEditor({ customer, close }: { customer?: Customer; close: () => void }) {
  const client = useQueryClient();
  const { api } = useAuth();
  const { register, handleSubmit, formState: { isDirty } } = useForm({
    defaultValues: {
      name: customer?.name ?? '',
      email: customer?.email ?? '',
      phone: customer?.phone ?? '',
    },
  });
  const [unit, setUnit] = useState<'cm' | 'in'>(customer?.unit ?? 'cm');
  const [fields, setFields] = useState(() =>
    Object.entries(customer?.measurements ?? {}).map(([name, amount]) => ({ name, value: String(amount) })),
  );
  const [error, setError] = useState('');
  const original = Object.entries(customer?.measurements ?? {});
  useUnsavedChanges(isDirty || unit !== (customer?.unit ?? 'cm') || fields.length !== original.length ||
    fields.some(({ name, value }, index) => name !== original[index][0] || value !== String(original[index][1])));
  function changeUnit(next: 'cm' | 'in') {
    if (next === unit) return;
    const factor = next === 'cm' ? 2.54 : 1 / 2.54;
    setFields((current) =>
      current.map((field) => ({
        ...field,
        value: field.value ? String(Number((Number(field.value) * factor).toFixed(4))) : '',
      })),
    );
    setUnit(next);
  }
  const save = useMutation({
    mutationFn: async (details: { name: string; email: string; phone: string }) => {
      const measurements: Record<string, number> = Object.create(null);
      const names = new Set<string>();
      for (const field of fields) {
        const key = field.name.trim();
        if (!key || !(Number(field.value) > 0) || names.has(key.toLowerCase())) {
          throw new Error('Give each measurement a distinct name and a value greater than zero.');
        }
        measurements[key] = Number(field.value);
        names.add(key.toLowerCase());
      }
      const body = {
        name: details.name.trim(),
        email: details.email.trim() || null,
        phone: details.phone.trim() || null,
        unit,
        measurements,
      };
      if (customer) await api.put(customersPath + '/' + customer.id, body);
      else await api.post(customersPath, body);
    },
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['backoffice', 'customers'] });
      close();
    },
    onError: (caught) =>
      setError(
        caught instanceof Error && caught.message.startsWith('Give each measurement')
          ? caught.message
          : problemText(caught),
      ),
  });
  return (
    <form
      className="studio-panel"
      onSubmit={handleSubmit((data) => {
        setError('');
        save.mutate(data);
      })}
    >
      <h2>{customer ? 'Edit ' + customer.name : 'New walk-in customer'}</h2>
      <fieldset disabled={save.isPending}>
        <label>
          Customer name
          <input autoFocus required maxLength={160} autoComplete="off" {...register('name', { required: true })} />
        </label>
        <div className="studio-fields">
          <label>
            Phone
            <input type="tel" {...register('phone')} />
          </label>
          <label>
            Email
            <input type="email" {...register('email')} />
          </label>
        </div>
        <h3>Walk-in measurements</h3>
        <p className="studio-hint">Only this shop can access these measurements.</p>
        <label>
          Measurement unit
          <select value={unit} onChange={(e) => changeUnit(e.target.value as 'cm' | 'in')}>
            <option value="cm">Centimetres</option>
            <option value="in">Inches</option>
          </select>
        </label>
        {fields.map((field, index) => (
          <div className="studio-choice" key={index}>
            <label>
              Measurement {index + 1}
              <input
                required
                value={field.name}
                onChange={(e) => {
                  const name = e.target.value;
                  setFields((current) => current.map((item, i) => (i === index ? { ...item, name } : item)));
                }}
              />
            </label>
            <label>
              Value ({unit})
              <input
                type="number"
                min=".0001"
                step="any"
                required
                value={field.value}
                onChange={(e) => {
                  const value = e.target.value;
                  setFields((current) => current.map((item, i) => (i === index ? { ...item, value } : item)));
                }}
              />
            </label>
            <button
              type="button"
              onClick={() => setFields((current) => current.filter((_, i) => i !== index))}
            >
              Remove field
            </button>
          </div>
        ))}
        <button type="button" onClick={() => setFields((current) => [...current, { name: '', value: '' }])}>
          Add measurement
        </button>
        {error && (
          <p className="studio-error" role="alert">
            {error}
          </p>
        )}
        <div className="studio-actions studio-form-end">
          <button className="studio-primary" type="submit">
            Save customer
          </button>
          <button type="button" onClick={close}>
            Cancel
          </button>
        </div>
      </fieldset>
    </form>
  );
}

export function Customers() {
  const { api } = useAuth();
  const [search, setSearch] = useState('');
  const [editing, setEditing] = useState<Customer | 'new' | null>(null);
  const query = useQuery({
    queryKey: ['backoffice', 'customers', 'list', search],
    queryFn: async ({ signal }) =>
      (await api.get<Customer[]>(customersPath, { params: { search }, signal })).data,
  });
  return (
    <>
      <header className="studio-heading">
        <div>
          <h1>Customers</h1>
          <p>Shop members and walk-in customers.</p>
        </div>
        <button className="studio-primary" disabled={!!editing} onClick={() => setEditing('new')}>
          New walk-in
        </button>
      </header>
      {editing && (
        <WalkInEditor
          key={editing === 'new' ? 'new' : editing.id}
          customer={editing === 'new' ? undefined : editing}
          close={() => setEditing(null)}
        />
      )}
      <div className="studio-filterbar">
        <label>
          Search customers
          <input
            type="search"
            value={search}
            placeholder="Name, email or phone"
            onChange={(e) => setSearch(e.target.value)}
          />
        </label>
      </div>
      {query.isLoading && <p role="status">Loading customers…</p>}
      {query.isError && (
        <p role="alert">
          {problemText(query.error)} <button onClick={() => void query.refetch()}>Retry</button>
        </p>
      )}
      {query.data &&
        (query.data.length === 0 ? (
          <div className="studio-empty">
            <h2>{search ? 'No matching customers' : 'No customers yet'}</h2>
            {search ? (
              <button onClick={() => setSearch('')}>Clear search</button>
            ) : (
              <p>Create a walk-in record when someone visits your shop.</p>
            )}
          </div>
        ) : (
          <ul className="studio-simple-list">
            {query.data.map((person) => (
              <li key={person.kind + person.id}>
                <div>
                  <strong><Link to={`${customersPath}/${person.kind}/${person.id}`}>{person.name}</Link></strong>
                  <small>
                    {person.kind === 'walk-in' ? 'Walk-in' : 'Shop member'}
                    {person.email && ' · ' + person.email}
                    {person.phone && ' · ' + person.phone}
                  </small>
                </div>
                <div className="studio-actions">
                  <Link className="page-action" to={`${customersPath}/${person.kind}/${person.id}`} aria-label={'View ' + person.name}>View details</Link>
                  {person.kind === 'walk-in' && (
                    <button disabled={!!editing} aria-label={'Edit ' + person.name} onClick={() => setEditing(person)}>Edit</button>
                  )}
                </div>
              </li>
            ))}
          </ul>
        ))}
    </>
  );
}

export function CustomerDetail() {
  const { kind, id } = useParams();
  const { api } = useAuth();
  const [editing, setEditing] = useState(false);
  const query = useQuery({
    queryKey: ['backoffice', 'customers', 'detail', kind, id],
    queryFn: async ({ signal }) => (await api.get<Customer>(`${customersPath}/${kind}/${id}`, { signal })).data,
  });
  const person = query.data;
  return (
    <>
      <Link className="page-action page-back" to={customersPath}>Back to customers</Link>
      {query.isPending && <p role="status">Loading customer details...</p>}
      {query.isError && <p role="alert">{problemText(query.error)} <button onClick={() => void query.refetch()}>Retry</button></p>}
      {person && <>
        <header className="studio-heading">
          <div>
            <h1>{person.name}</h1>
            <p>{person.kind === 'walk-in' ? 'Walk-in customer' : 'Shop member'}</p>
          </div>
          {person.kind === 'walk-in' && !editing && (
            <div className="order-heading">
              <Link className="studio-primary" to={'/backoffice/orders/new?customer=' + person.id}>New order</Link>
              <button onClick={() => setEditing(true)}>Edit customer</button>
            </div>
          )}
        </header>
        {editing && person.kind === 'walk-in' ? <WalkInEditor key={person.id} customer={person} close={() => setEditing(false)} /> : (
          <div className="customer-details">
            <section className="studio-panel">
              <h2>Contact details</h2>
              <dl>
                <dt>Phone</dt><dd>{person.phone ? <a href={'tel:' + person.phone}>{person.phone}</a> : 'Not provided'}</dd>
                <dt>Email</dt><dd>{person.email ? <a href={'mailto:' + person.email}>{person.email}</a> : 'Not provided'}</dd>
              </dl>
            </section>
            {person.kind === 'walk-in' && <section className="studio-panel">
              <h2>Walk-in measurements</h2>
              {Object.keys(person.measurements).length ? <dl>
                {Object.entries(person.measurements).map(([name, amount]) => (
                  <div key={name}><dt>{name}</dt><dd>{amount} {person.unit}</dd></div>
                ))}
              </dl> : <p>No measurements recorded yet.</p>}
            </section>}
          </div>
        )}
      </>}
    </>
  );
}
