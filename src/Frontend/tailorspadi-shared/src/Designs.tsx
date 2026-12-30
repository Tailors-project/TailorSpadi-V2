import { defaultTimeZone } from './regional';
import { useBusinessAccess } from './businessAccess';
import { useState } from 'react';
import { Link, useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useFulfillmentChoice } from './FulfillmentOptions';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';
import { DesignPhotos } from './DesignPhotos';
import { shopToday, price, dateLabel, type Item } from './Orders';
import { confirmLengths, fabricLabel, lengthValue, LengthInput, measurementDue, TemplatePicker, type Unit, useMeasurementSettings, type Wearer } from './measurements';

interface Summary {
  id: string; name: string; customerName: string; status: string; revision: number;
  orderId?: string; preferredDate?: string; createdAtUtc: string;
}
interface Terms {
  price: number; completionDate: string; notes: string; validDays: number;
  fabricProvider: string; fabricPrice?: number; requiredMeasurements: string[];
}
interface Quote {
  version: number; terms: Terms; expiresAtUtc: string; accepted: boolean | null;
}
interface Details { request: Summary; design: Item; quotes: Quote[] }

export default function Designs({ management }: { management: boolean }) {
  const { id } = useParams();
  const [conflict, setConflict] = useState('');
  const root = management ? '/backoffice/orders' : '/customer/orders';
  const path = root + '/designs';
  const { api, session } = useAuth();
  const [params] = useSearchParams();
  const page = Math.max(1, Number.parseInt(params.get('page') ?? '', 10) || 1);
  const list = useQuery({
    queryKey: ['designs', session?.user.id, path, page], enabled: !id, staleTime: 0,
    queryFn: async ({ signal }) => (await api.get<Summary[]>(path, { signal, params: { page } })).data,
  });
  const detail = useQuery({
    queryKey: ['designs', session?.user.id, path, id], enabled: !!id && id !== 'new', staleTime: 0,
    queryFn: async ({ signal }) => (await api.get<Details>(path + '/' + id, { signal })).data,
  });
  const query = id ? detail : list;
  return <section className="order-page">
    <Link className="page-action page-back" to={id ? path : root}>{id ? 'All design requests' : 'All orders'}</Link>
    {conflict && <p role="alert">{conflict}</p>}
    {id === 'new' && !management ? <DesignForm path={path} /> : <>
      {query.isLoading && <p role="status">Loading requests…</p>}
      {query.isError && <p role="alert">{toProblem(query.error).title} <button onClick={() => void query.refetch()}>Retry</button></p>}
      {!id && <>
        <div className="order-heading">
          <h1>Custom designs</h1>
          {!management && <Link className="solid-action" to={path + '/new'}>Request a design</Link>}
        </div>
        {list.data?.length === 0 && <p>No design requests here yet.</p>}
        {list.data?.slice(0, 20).map(row => <Link className="order-panel order-heading" key={row.id} to={path + '/' + row.id}>
          <strong>{row.name}</strong>
          <span>{management && row.customerName + ' · '}{dateLabel(row.createdAtUtc)}</span>
          <span className="order-status" data-status={row.status}>{row.status}</span>
        </Link>)}
        <nav className="order-heading" aria-label="Request pages">
          {page > 1 && <Link to={'?page=' + (page - 1)}>Previous</Link>}
          {list.data && list.data.length > 20 && <Link to={'?page=' + (page + 1)}>Next</Link>}
        </nav>
      </>}
      {id && detail.data && <DesignRecord report={setConflict} key={id + '-' + detail.data.request.revision} details={detail.data} management={management} root={root} />}
    </>}
  </section>;
}

function Provider({ initial, onChange }: { initial: string; onChange?: (value: string) => void }) {
  return <label>Fabric provider
    <select name="fabricProvider" defaultValue={initial} onChange={e => onChange?.(e.target.value)}>
      <option value="undecided">Decide later</option>
      <option value="customer">Customer</option>
      <option value="tailor">Tailor</option>
    </select>
  </label>;
}

function DesignForm({ path }: { path: string }) {
  const { api, session } = useAuth();
  const navigate = useNavigate();
  const draft: Item | undefined = useLocation().state?.design;
  const [requestId] = useState(() => crypto.randomUUID());
  const [photos, setPhotos] = useState<string[]>([]);
  const [selected, setSelected] = useState('');
  const [unit, setUnit] = useState<Unit>('in');
  const [rows, setRows] = useState([{ field: '', value: '' }]);
  const [invalid, setInvalid] = useState('');
  const [share, setShare] = useState<string[]>([]);
  const profiles = useQuery({
    queryKey: ['shop', session?.user.id, '/customer/measurements'],
    queryFn: async ({ signal }) => (await api.get<Wearer[]>('/customer/measurements', { signal })).data,
  });
  const current = profiles.data?.find(row => row.id === selected);
  const submit = useMutation({
    mutationFn: async ({ data, values }: { data: FormData; values: Record<string, number> }) => (await api.post<Details>(path, {
      requestId, name: data.get('name'), description: data.get('description'), quantity: Number(data.get('quantity')),
      preferredDate: data.get('preferredDate') || null, fabricProvider: data.get('fabricProvider'), photos,
      wearer: current?.wearer || data.get('wearer'), unit: current?.unit ?? unit, measurements: values,
    })).data,
    onSuccess: data => navigate(path + '/' + data.request.id, { replace: true }),
  });
  function send(data: FormData) {
    setInvalid('');
    const values: Record<string, number> = Object.create(null);
    if (selected === 'new') {
      for (const row of rows) {
        const field = row.field.trim();
        const value = lengthValue(row.value);
        if (!field || !(value > 0 && value <= 10000) || Object.keys(values).some(name => name.toLowerCase() === field.toLowerCase())) {
          return setInvalid('Enter distinct names and positive measurements.');
        }
        values[field] = value;
      }
      if (!confirmLengths(values, unit)) return;
    } else if (current) {
      for (const [field, value] of Object.entries(current.values)) if (share.includes(field)) values[field] = value;
    }
    submit.mutate({ data, values });
  }
  return <form onSubmit={e => { e.preventDefault(); send(new FormData(e.currentTarget)); }}>
    <h1>Request a custom design</h1>
    <p>Describe what you’d like. Your tailor will send a price and completion date for approval.</p>
    <fieldset className="order-panel" disabled={submit.isPending}>
      <label>Garment name<input name="name" required defaultValue={draft?.name} maxLength={160} placeholder="e.g. Embroidered kaftan" /></label>
      <label>Design description<textarea name="description" required maxLength={1000} defaultValue={draft?.instructions}
        placeholder="Describe the fit, fabric and details you want." /></label>
      <label>Quantity<input name="quantity" required type="number" min="1" max="200" defaultValue={draft?.quantity ?? 1} /></label>
      <Provider initial="undecided" />
      <label>Preferred completion date (optional)<input name="preferredDate" type="date" min={shopToday()} /></label>
      <DesignPhotos photos={photos} change={setPhotos} />
      <label>Measurement profile
        <select value={selected} onChange={event => { setSelected(event.target.value); setShare([]); }}>
          <option value="">Provide measurements later</option>
          <option value="new">Enter new measurements</option>
          {profiles.data?.map(row => <option key={row.id} value={row.id}>{[row.wearer, row.name].filter(Boolean).join(' · ')}</option>)}
        </select>
      </label>
      {selected === 'new' && <>
        <p>These measurements apply only to this request.</p>
        <label>Measurement unit<select value={unit} onChange={e => {
          if (rows.some(row => row.value) && !window.confirm('Change the unit for these numbers without converting them?')) return;
          setUnit(e.target.value as Unit);
        }}><option value="in">Inches</option><option value="cm">Centimetres</option></select></label>
        {rows.map((row, i) => <div className="measure-row" key={i}>
          <label>Measurement {i + 1}<input required maxLength={80} placeholder="e.g. Chest" value={row.field}
            onChange={e => setRows(rows.map((r, j) => i === j ? { ...r, field: e.target.value } : r))} /></label>
          <LengthInput required field={row.field || 'Measurement ' + (i + 1)} label={'Length (' + unit + ')'} unit={unit} value={row.value}
            change={value => setRows(rows.map((r, j) => i === j ? { ...r, value } : r))} />
          {rows.length > 1 && <button type="button" onClick={() => setRows(rows.filter((_, j) => j !== i))}>Remove field {i + 1}</button>}
        </div>)}
        <button type="button" disabled={rows.length >= 64} onClick={() => setRows([...rows, { field: '', value: '' }])}>Add measurement</button>
      </>}
      {invalid && <p role="alert">{invalid}</p>}
      {profiles.isError && <button type="button" onClick={() => void profiles.refetch()}>Retry loading profiles</button>}
      {!current?.wearer && <label>Wearer’s full name (optional)<input name="wearer" maxLength={160} placeholder="Leave blank for yourself" /></label>}
      {current && <>
        <p>Only checked measurements will be shared with this tailor.</p>
        {measurementDue(current.confirmedAtUtc) && <p>Review these older measurements before sharing, or leave them unchecked.</p>}
        {Object.entries(current.values).map(([field, value]) => <label key={field} className="design-check">
          <input type="checkbox" checked={share.includes(field)} onChange={e => setShare(e.target.checked
            ? [...share, field] : share.filter(name => name !== field))} />{field} · {value} {current.unit}
        </label>)}
      </>}
      {submit.isError && <p role="alert">{toProblem(submit.error).title}</p>}
      <button className="solid-action" disabled={profiles.isFetching && !!selected}>Send design request</button>
    </fieldset>
  </form>;
}

function DesignRecord({ details, management, root, report }: { report: (message: string) => void; details: Details; management: boolean; root: string }) {
  const { api } = useAuth();
  const client = useQueryClient();
  const { request, design, quotes } = details;
  const choice = useFulfillmentChoice(false, !management && request.status === 'Quoted');
  const latest = quotes.at(-1);
  const terms = latest?.terms;
  const settings = useMeasurementSettings(management);
  const can = useBusinessAccess();
  const [provider, setProvider] = useState(terms?.fabricProvider ?? design.fabricProvider);
  const [fields, setFields] = useState(terms?.requiredMeasurements.join(', ') ?? '');
  const [editing, setEditing] = useState(!terms);
  const action = useMutation({
    mutationFn: (body: object) => api.post(root + '/designs/' + request.id + (management ? '/quotes' : '/answer'),
      { ...body, revision: request.revision }),
    onMutate: () => report(''),
    onError: error => report(toProblem(error).title),
    onSettled: async () => {
      await client.invalidateQueries({ queryKey: ['designs'] });
      await client.invalidateQueries({ queryKey: ['orders'] });
    },
  });
  return <>
    <div className="order-heading"><h1>{design.name}</h1><span className="order-status">{request.status}</span></div>
    <section className="order-panel">
      <h2>{request.customerName} · {design.quantity} {design.quantity === 1 ? 'garment' : 'garments'}</h2>
      <p>{design.instructions}</p>
      <p>For {design.wearer} · {terms ? 'Original request · ' : ''}{fabricLabel(design.fabricProvider)}</p>
      {request.preferredDate && <p>Preferred date · {dateLabel(request.preferredDate)}</p>}
      {Object.entries(design.measurements).map(([field, value]) =>
        <span key={field} className="order-measure">{field} · {value} {design.unit}</span>)}
      <DesignPhotos photos={design.photos ?? []} />
    </section>
    {[...quotes].reverse().map(quote => {
      const offer = quote.terms;
      return <section key={quote.version} className="order-panel">
        <h2>Quote {quote.version} · {price(offer.price * design.quantity)}</h2>
        <p>{price(offer.price)} each · Due {dateLabel(offer.completionDate)}</p>
        <p>{fabricLabel(offer.fabricProvider)}</p>
        {offer.fabricPrice != null && <p>Fabric per garment · {price(offer.fabricPrice)}</p>}
        {offer.requiredMeasurements.length > 0 && <p>Required measurements · {offer.requiredMeasurements.join(', ')}</p>}
        {offer.notes && <p>{offer.notes}</p>}
        <p>{quote.accepted != null ? (quote.accepted ? 'Quote accepted' : 'Quote declined') :
          latest !== quote ? 'Superseded' : 'Expires ' + new Date(quote.expiresAtUtc).toLocaleString('en-GB', { timeZone: defaultTimeZone })}</p>
        {!management && latest === quote && request.status === 'Quoted' && <div className="order-heading">
          {choice.fields}
          <button className="solid-action" disabled={action.isPending || !choice.ready} onClick={() => {
            if (window.confirm('Accept this quote and place the order?')) action.mutate({ accept: true, ...choice.input });
          }}>Accept quote</button>
          <button disabled={action.isPending} onClick={() => {
            if (window.confirm('Decline this quote?')) action.mutate({ accept: false });
          }}>Decline quote</button>
        </div>}
      </section>;
    })}
    {request.orderId && <Link className="page-action" to={root + '/' + request.orderId}>View accepted order</Link>}
    {management && can('ManageQuotes') && !request.orderId && (!editing ?
      <button className="studio-primary" onClick={() => setEditing(true)}>Revise, extend or resend quote</button> :
      <form onSubmit={e => {
        e.preventDefault();
        const data = new FormData(e.currentTarget);
        action.mutate({ price: Number(data.get('price')), completionDate: data.get('date'), validDays: Number(data.get('days')),
          notes: data.get('notes'), fabricProvider: provider, fabricPrice: data.get('fabric') ? Number(data.get('fabric')) : null,
          requiredMeasurements: fields.split(',').map(field => field.trim()).filter(Boolean) });
      }}>
        <fieldset className="order-panel" disabled={action.isPending}>
          <legend>{terms ? 'New quote version' : 'Prepare quote'}</legend>
          <label>Price per garment (₦)<input name="price" type="number" min=".01" step=".01" required defaultValue={terms?.price} /></label>
          <Provider initial={provider} onChange={setProvider} />
          {provider === 'tailor' && <label>Fabric portion per garment (optional)<input name="fabric" type="number" min="0" step=".01" defaultValue={terms?.fabricPrice} /></label>}
          <label>Completion date<input name="date" type="date" required min={shopToday()} defaultValue={terms?.completionDate} /></label>
          <label>Valid for (days)<input name="days" type="number" min="1" max="365" required defaultValue={terms?.validDays ?? 7} /></label>
          <TemplatePicker settings={settings.data} apply={template => setFields(template.fields.join(', '))} />
          <label>Required measurements, separated by commas<input value={fields} onChange={e => setFields(e.target.value)} placeholder="Chest, Sleeve length" /></label>
          <label>Quote notes (optional)<textarea name="notes" maxLength={1000} defaultValue={terms?.notes} /></label>
          {terms && <p>Sending this version replaces the previous offer and starts a new validity period.</p>}
          <button className="studio-primary">Send quote</button>
        </fieldset>
      </form>)}

  </>;
}
