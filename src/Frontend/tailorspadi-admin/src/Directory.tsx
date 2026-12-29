import { useQuery } from '@tanstack/react-query';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { Support, ProblemAlert, toProblem, useAuth } from 'tailorspadi-shared';
import { formatBusinessTime } from './time';

type Metrics = Record<string, number | null>;
type Event = { action: string; createdAtUtc: string; actor?: string; previousValue?: string; newValue?: string };
export type Overview = { role: string; businesses: Metrics; usage?: Metrics; activity?: Event[]; failedEmails?: number; support?: { pending: number; active: number } };
type Business = { id: string; businessName: string; status: string; owner: string; state: string; country: string; createdAtUtc: string };
type Profile = { overview: Business & Record<string, string>; activity: Event[]; usage?: Metrics };

const names: Record<string, string> = {
  newThisMonth: 'New this month', incomplete: 'Incomplete onboarding', publishedStyles: 'Published styles',
  storageBytes: 'Storage used', ownerEmail: 'Owner email', ownerPhone: 'Owner phone', createdAtUtc: 'Registered',
  businessName: 'Business name', subdomain: 'Shop address',
};
const label = (key: string) => names[key] ?? key[0].toUpperCase() + key.slice(1);

function MetricsList({ data }: { data: Metrics }) {
  return <dl className="admin-metrics">{Object.entries(data).map(([key, value]) =>
    <div key={key}><dt>{label(key)}</dt><dd>{value == null ? 'Unavailable' :
      key === 'storageBytes' ? value.toLocaleString() + ' bytes' : value.toLocaleString()}</dd></div>)}</dl>;
}

function Activity({ items }: { items: Event[] }) {
  return items.length ? <ol className="list-unstyled">{items.map((item, index) =>
    <li key={index} className="border-top py-2">
      <strong>{item.action.replaceAll('.', ' ').replaceAll('-', ' ')}</strong>
      {item.actor && ' · ' + item.actor}
      {item.action === 'admin.role' && ' · ' + item.previousValue + ' → ' + item.newValue}
      <div>{formatBusinessTime(item.createdAtUtc)}</div>
    </li>)}</ol> : <p>No activity yet.</p>;
}

export function Dashboard({ data }: { data: Overview }) {
  return <>
    <h1>TailorSpadi Administration</h1>
    <h2>Business overview</h2>
    <MetricsList data={data.businesses} />
    {data.usage && <><h2>Platform usage</h2><MetricsList data={data.usage} /></>}
    {data.support && <>
      <h2>Support</h2>
      <MetricsList data={{ 'Requests awaiting support': data.support.pending, 'Active access sessions': data.support.active }} />
    </>}
    {data.activity && <>
      <h2>Operations</h2>
      <p>Failed email deliveries · {data.failedEmails}</p>
      <h3 className="h5">Recent administrator activity</h3>
      <Activity items={data.activity} />
    </>}
  </>;
}

export function Directory() {
  const { api } = useAuth();
  const [params, setParams] = useSearchParams();
  const query = useQuery({
    queryKey: ['businesses', params.toString()], gcTime: 0, staleTime: 0,
    queryFn: async ({ signal }) => (await api.get<{ rows: Business[]; total: number; page: number }>(
      '/admin/businesses', { params, signal })).data,
  });
  const data = query.data;
  function go(page: number) {
    const next = new URLSearchParams(params);
    next.set('page', String(page));
    setParams(next);
  }
  return <>
    <h1>Business directory</h1>
    <form className="admin-fields" key={params.toString()} onSubmit={event => {
      event.preventDefault();
      const next = new URLSearchParams();
      new FormData(event.currentTarget).forEach((value, key) => {
        if (String(value).trim()) next.set(key, String(value).trim());
      });
      setParams(next);
    }}>
      <label className="w-100">Search businesses
        <input className="form-control" name="search" defaultValue={params.get('search') ?? ''}
          placeholder="Business, owner, email, phone or shop address" />
      </label>
      <label>Business status<select className="form-select" name="status" defaultValue={params.get('status') ?? ''}>
        <option value="">Any status</option>
        {['Active', 'Suspended', 'Deactivated', 'Onboarding'].map(status => <option key={status}>{status}</option>)}
      </select></label>
      <label>Onboarding<select className="form-select" name="complete" defaultValue={params.get('complete') ?? ''}>
        <option value="">Any stage</option><option value="true">Complete</option><option value="false">Incomplete</option>
      </select></label>
      <label>Registration date<input className="form-control" type="date" name="registered" defaultValue={params.get('registered') ?? ''} /></label>
      <label>Country<input className="form-control" name="country" defaultValue={params.get('country') ?? ''} /></label>
      <label>State<input className="form-control" name="state" defaultValue={params.get('state') ?? ''} /></label>
      <button className="btn btn-primary">Search</button>
      <button className="btn btn-outline-secondary" type="reset" onClick={() => setParams({})}>Clear filters</button>
    </form>
    {query.error ? <ProblemAlert message={toProblem(query.error).title} /> : !data ? <p>Loading businesses…</p> : <>
      <p role="status">{data.total} {data.total === 1 ? 'business' : 'businesses'} found</p>
      {data.rows.map(row => <article key={row.id}>
        <Link className="fw-bold" to={row.id + '?' + params}>{row.businessName || row.owner}</Link>
        <div>{row.status} · {row.owner} · {[row.state, row.country].filter(Boolean).join(', ')}</div>
        <small>Registered {formatBusinessTime(row.createdAtUtc)}</small>
      </article>)}
      {data.page > 1 && <button className="btn btn-outline-secondary" onClick={() => go(data.page - 1)}>Previous</button>}
      {data.page * 20 < data.total && <button className="btn btn-outline-secondary" onClick={() => go(data.page + 1)}>Next</button>}
    </>}
  </>;
}

export function BusinessProfile({ support }: { support: boolean }) {
  const { api } = useAuth();
  const { id } = useParams();
  const [params, setParams] = useSearchParams();
  const query = useQuery({
    queryKey: ['business', id], gcTime: 0, staleTime: 0,
    queryFn: async ({ signal }) => (await api.get<Profile>('/admin/businesses/' + id, { signal })).data,
  });
  const data = query.data;
  const filters = new URLSearchParams(params);
  filters.delete('tab');
  const tab = params.get('tab') ?? 'Overview';
  return <>
    <Link to={'/admin/businesses?' + filters}>Back to results</Link>
    {query.error ? <ProblemAlert message={toProblem(query.error).title} /> : !data ? <p>Loading business…</p> : <>
      <h1>{data.overview.businessName || data.overview.owner}</h1>
      <nav className="admin-fields" aria-label="Business profile">
        {['Overview', ...(data.usage ? ['Usage'] : []), 'Activity', ...(support ? ['Support'] : [])].map(name =>
          <button key={name} className={name === tab ? 'btn btn-primary' : 'btn btn-outline-secondary'}
            aria-pressed={name === tab} onClick={() => { filters.set('tab', name); setParams(filters); }}>{name}</button>)}
      </nav>
      {tab === 'Support' && support && id ? <Support key={id} admin shop={id} /> : tab === 'Activity' ? <Activity items={data.activity} /> : tab === 'Usage' && data.usage ?
        <MetricsList data={data.usage} /> : <dl className="admin-metrics">
          {Object.entries(data.overview).map(([key, value]) => <div key={key}><dt>{label(key)}</dt>
            <dd>{key === 'createdAtUtc' ? formatBusinessTime(value) : value || '—'}</dd></div>)}
        </dl>}
    </>}
  </>;
}
