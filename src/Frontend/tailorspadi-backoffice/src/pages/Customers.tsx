import { useBusinessAccess } from 'tailorspadi-shared';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useForm } from 'react-hook-form';
import { useAuth, History, LengthInput, convertLength, lengthValue, confirmLengths, measurementDue,
  useMeasurementSettings, TemplatePicker, type Version, type Wearer, type Unit } from 'tailorspadi-shared';
import { problemText } from '../catalog/catalog';
import { useUnsavedChanges } from '../catalog/useUnsavedChanges';

export interface Customer {
  id: string;
  name: string;
  email: string | null;
  phone: string | null;
  kind: 'member' | 'walk-in';
  unit: 'cm' | 'in' | null;
  wearers?: Wearer[];
  history?: Version[];
  confirmedAtUtc?: string | null;
  measurements: Record<string, number>;
}
const customersPath = '/backoffice/customers';

function WalkInEditor({ customer, close, wearer }: { customer?: Customer; close: () => void; wearer?: Wearer | 'new' }) {
  const settings = useMeasurementSettings().data;
  const can = useBusinessAccess();
  const profile = wearer && wearer !== 'new' ? wearer : undefined;
  const values = wearer ? profile?.values : customer?.measurements;
  const sourceUnit = wearer ? profile?.unit : customer?.unit;
  const confirmed = wearer ? profile?.confirmedAtUtc : customer?.confirmedAtUtc;
  const client = useQueryClient();
  const { api } = useAuth();
  const { register, handleSubmit, formState: { isDirty } } = useForm({
    defaultValues: {
      name: wearer ? profile?.wearer ?? '' : customer?.name ?? '',
      label: profile?.name ?? '',
      email: customer?.email ?? '',
      phone: customer?.phone ?? '',
    },
  });
  const [confirm, setConfirm] = useState(false);
  const [chosen, setUnit] = useState<Unit>();
  const unit = chosen ?? settings?.unit ?? sourceUnit ?? 'in';
  const [fields, setFields] = useState<{ name: string; value: string; unit: Unit }[]>(() =>
    Object.entries(values ?? {}).map(([name, amount]) => ({ name, value: String(amount), unit: sourceUnit ?? unit })),
  );
  const [error, setError] = useState('');
  const original = Object.entries(values ?? {});
  useUnsavedChanges(isDirty || fields.length !== original.length ||
    fields.some(({ name, value }, index) => name !== original[index][0] || value !== String(original[index][1])));
  const save = useMutation({
    mutationFn: async (details: { name: string; email: string; phone: string; label: string }) => {
      const measurements: Record<string, number> = Object.create(null);
      const names = new Set<string>();
      const storedUnit = fields.every(field => field.unit === sourceUnit) ? sourceUnit ?? unit : unit;
      for (const field of fields) {
        const key = field.name.trim();
        if (!key || !(lengthValue(field.value) > 0) || names.has(key.toLowerCase())) {
          throw new Error('Give each measurement a distinct name and a value greater than zero.');
        }
        measurements[key] = convertLength(lengthValue(field.value), field.unit, storedUnit);
        names.add(key.toLowerCase());
      }
      if (!confirmLengths(measurements, storedUnit)) throw new Error('Check the values or measurement unit before saving.');
      const verification = { confirm, expectedConfirmation: confirmed, expectUndated: confirmed === null };
      if (wearer && customer) {
        const path = customersPath + '/' + customer.id + '/wearers';
        const data = { wearer: details.name, name: details.label, values: measurements, unit: storedUnit, ...verification };
        if (profile) await api.put(path + '/' + profile.id, data);
        else await api.post(path, data);
        return;
      }
      const body = {
        ...verification,
        name: details.name.trim(),
        email: details.email.trim() || null,
        phone: details.phone.trim() || null,
        unit: storedUnit,
        measurements: can('RecordMeasurements') ? measurements : undefined,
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
        caught instanceof Error && /^(Give each measurement|Check the values)/.test(caught.message)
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
      <h2>{wearer ? 'Wearer profile' : customer ? 'Edit ' + customer.name : 'New walk-in customer'}</h2>
      <fieldset disabled={save.isPending}>
        <label>
          {wearer ? 'Wearer’s full name' : 'Customer name'}
          <input readOnly={!wearer && !can('EditCustomers')} autoFocus required maxLength={160} autoComplete="off" {...register('name', { required: true })} />
        </label>
        {wearer ? <label>Profile label (optional)<input {...register('label')} maxLength={80} placeholder="e.g. Daughter" /></label> : <div className="studio-fields">
          <label>
            Phone
            <input type="tel" readOnly={!can('EditCustomers')} {...register('phone')} />
          </label>
          <label>
            Email
            <input type="email" readOnly={!can('EditCustomers')} {...register('email')} />
          </label>
        </div>}
        {can('RecordMeasurements') && <><h3>Walk-in measurements</h3>
        <p className="studio-hint">Only this shop can access these measurements.</p>
        <TemplatePicker settings={settings} apply={template => {
          const missing = template.fields.filter(name => !fields.some(field => field.name.toLowerCase() === name.toLowerCase()));
          setFields([...fields, ...missing.map(name => ({ name, value: '', unit }))]);
        }} />
        <label>
          Measurement unit
          <select value={unit} onChange={(e) => setUnit(e.target.value as 'cm' | 'in')}>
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
            <LengthInput field={field.name || 'measurement ' + (index + 1)} label={'Value (' + unit + ')'} required unit={unit}
              value={field.unit === unit || !Number.isFinite(lengthValue(field.value)) ? field.value :
                String(convertLength(lengthValue(field.value), field.unit, unit))}
              change={value => setFields(current => current.map((item, i) => i === index ? { ...item, value, unit } : item))} />
            <button
              type="button"
              onClick={() => setFields((current) => current.filter((_, i) => i !== index))}
            >
              Remove field
            </button>
          </div>
        ))}
        <button type="button" onClick={() => setFields((current) => [...current, { name: '', value: '', unit }])}>
          Add measurement
        </button>
        {original.length > 0 && measurementDue(confirmed) && <label className="studio-check">
          <input type="checkbox" checked={confirm} onChange={e => setConfirm(e.target.checked)} />
          I confirm these measurements are up to date
        </label>}
        </>}
        {error && (
          <p className="studio-error" role="alert">
            {error}
          </p>
        )}
        <div className="studio-actions studio-form-end">
          <button className="studio-primary" type="submit">
            {wearer ? 'Save wearer' : 'Save customer'}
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
  const can = useBusinessAccess();
  const { api } = useAuth();
  const [search, setSearch] = useState('');
  const [params, setParams] = useSearchParams();
  const [editing, setEditing] = useState<Customer | 'new' | null>(can('EditCustomers') && params.has('new') ? 'new' : null);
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
        {can('EditCustomers') && <button className="studio-primary" disabled={!!editing} onClick={() => setEditing('new')}>
          New walk-in
        </button>}
      </header>
      {editing && (
        <WalkInEditor
          key={editing === 'new' ? 'new' : editing.id}
          customer={editing === 'new' ? undefined : editing}
          close={() => { setEditing(null); if (params.has('new')) setParams({}, { replace: true }); }}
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
                  {person.kind === 'walk-in' && can('EditCustomers') && (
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
  const can = useBusinessAccess();
  const { kind, id } = useParams();
  const { api } = useAuth();
  const [editing, setEditing] = useState(false);
  const [wearer, setWearer] = useState<Wearer | 'new'>();
  const unit = useMeasurementSettings(kind === 'walk-in').data?.unit ?? 'in';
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
          {person.kind === 'walk-in' && !editing && !wearer && (
            <div className="order-heading">
              {can('CreateWalkIns') && <Link className="studio-primary" to={'/backoffice/orders/new?customer=' + person.id}>New order</Link>}
              {can('EditCustomers', 'RecordMeasurements') && <button onClick={() => setEditing(true)}>
                {can('EditCustomers') ? 'Edit customer' : 'Record measurements'}
              </button>}
            </div>
          )}
        </header>
        {wearer && person.kind === 'walk-in' ? <WalkInEditor customer={person} wearer={wearer} close={() => setWearer(undefined)} /> :
          editing && person.kind === 'walk-in' ? <WalkInEditor key={person.id} customer={person} close={() => setEditing(false)} /> : (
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
                  <div key={name}><dt>{name}</dt><dd>{convertLength(amount, person.unit ?? unit, unit)} {unit}</dd></div>
                ))}
              </dl> : <p>No measurements recorded yet.</p>}
              {Object.keys(person.measurements).length > 0 && measurementDue(person.confirmedAtUtc) && <p>Review and save to confirm these measurements.</p>}
              <History versions={person.history} unit={unit} />
              <h2>Other wearers</h2>
              {person.wearers?.map(row => <section key={row.id}>
                <h3>{row.wearer} {row.name && ' · ' + row.name}</h3>
                {Object.entries(row.values).map(([field, value]) =>
                  <p key={field}>{field} · {convertLength(value, row.unit, unit)} {unit}</p>)}
                {measurementDue(row.confirmedAtUtc) && <p>Review and save to confirm these measurements.</p>}
                <History versions={row.history} unit={unit} />
                {can('RecordMeasurements') && <button onClick={() => setWearer(row)}>Edit wearer</button>}
              </section>)}
              {can('RecordMeasurements') && <button onClick={() => setWearer('new')}>Add wearer</button>}
            </section>}
          </div>
        )}
      </>}
    </>
  );
}
