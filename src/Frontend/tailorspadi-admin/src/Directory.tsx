import { useQuery } from '@tanstack/react-query';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { Review } from './Subscriptions';
import { BusinessControls, Support, ProblemAlert, toProblem, useAuth } from 'tailorspadi-shared';
import { formatBusinessTime } from './time';

type Metrics = Record<string, number | null>;
type Event = { action: string; createdAtUtc: string; actor?: string; previousValue?: string; newValue?: string };
export type Overview = { role: string; businesses: Metrics; subscriptions?: Metrics; usage?: Metrics; activity?: Event[]; failedEmails?: number; support?: { pending: number; active: number } };
type Business = { closureRequestedUtc?: string; id: string; businessName: string; status: string; owner: string; state: string; country: string; createdAtUtc: string };
type Profile = { overview: Business & Record<string, string>; activity: Event[]; usage?: Metrics };

const names: Record<string, string> = {
  paid: 'Active paid subscriptions', trials: 'On trial', expiring: 'Expiring within 14 days', expired: 'Expired',
  received: 'Payments received (NGN)', pending: 'Awaiting verification (NGN)',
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
    {data.subscriptions && <><h2>Subscription overview</h2><MetricsList data={data.subscriptions} /></>}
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
    queryFn: async ({ signal }) => (await api.get<{ rows: Business[]; plans?: { id: string; name: string }[]; total: number; page: number }>(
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
      {!!data?.plans?.length && <>
        <label>Subscription plan<select className="form-select" name="plan" defaultValue={params.get('plan') ?? ''}>
          <option value="">All plans</option>
          {data.plans.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}
        </select></label>
        <label>Subscription status<select className="form-select" name="subscriptionStatus" defaultValue={params.get('subscriptionStatus') ?? ''}>
          <option value="">All subscriptions</option>
          {['Free', 'Trial', 'Paid', 'Complimentary', 'Pending', 'Expired'].map(s => <option key={s}>{s}</option>)}
        </select></label>
      </>}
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
        <div>{row.status}{row.closureRequestedUtc && " · Closure requested"} · {row.owner} · {[row.state, row.country].filter(Boolean).join(', ')}</div>
        <small>Registered {formatBusinessTime(row.createdAtUtc)}</small>
      </article>)}
      {data.page > 1 && <button className="btn btn-outline-secondary" onClick={() => go(data.page - 1)}>Previous</button>}
      {data.page * 20 < data.total && <button className="btn btn-outline-secondary" onClick={() => go(data.page + 1)}>Next</button>}
    </>}
  </>;
}

export function Audit({ role }: { role: string }) {
  const { api } = useAuth();
  const [params, setParams] = useSearchParams();
  const page = Number(params.get('page') || 1);
  const { data, error } = useQuery({
    queryKey: ['admin-audit', role, params.toString()], retry: false, gcTime: 0,
    queryFn: async ({ signal }) => (await api.get<(Event & { id: string; business?: string; recordId?: string })[]>(
      '/admin/audit', { params: { ...Object.fromEntries(params), page }, signal })).data,
  });
  const go = (number: number) => setParams({ ...Object.fromEntries(params), page: String(number) });
  return <section className="text-break"><h2>Audit history</h2>
    <form className="admin-fields" onSubmit={e => {
      e.preventDefault();
      const form = new FormData(e.currentTarget);
      setParams({ search: String(form.get('search')), category: String(form.get('category')) });
    }}>
      <label>Business, action or ID<input className="form-control" name="search" maxLength={100} defaultValue={params.get('search') ?? ''} /></label>
      <label>Category<select className="form-select" name="category" defaultValue={params.get('category') ?? ''}>
        <option value="">All available actions</option>
        {['Super', 'Operations'].includes(role) && <option value="tenant">Business</option>}
        {['Super', 'Subscription'].includes(role) && <option value="subscription">Subscription</option>}
        {['Super', 'Support'].includes(role) && <option value="support">Support</option>}
        {role === 'Super' && <option value="admin">Administration</option>}
      </select></label>
      <button className="btn btn-primary">Search history</button>
    </form>
    {error ? <ProblemAlert message={toProblem(error).title} /> : !data ? <p>Loading history…</p> : <>
      {!data.length && <p>No matching actions.</p>}
      {data.slice(0, 25).map(row => <article key={row.id}>
        <strong>{row.action}</strong> · {row.business} · {formatBusinessTime(row.createdAtUtc)}
        <p>Actor · {row.actor ?? 'System'} {row.recordId && ' · Record ' + row.recordId}</p>
      </article>)}
      <button className="btn btn-link" disabled={page <= 1} onClick={() => go(page - 1)}>Previous</button>
      <button className="btn btn-link" disabled={data.length <= 25} onClick={() => go(page + 1)}>Next</button>
    </>}
  </section>;
}

export function BusinessProfile({ support, billing, controls, superAdmin }: { superAdmin: boolean; controls: boolean; support: boolean; billing: boolean }) {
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
        {['Overview', ...(billing ? ['Subscription'] : []), ...(data.usage ? ['Usage'] : []), 'Activity', ...(controls && data.overview.status !== 'Onboarding' ? ['Controls'] : []), ...(support ? ['Support'] : [])].map(name =>
          <button key={name} className={name === tab ? 'btn btn-primary' : 'btn btn-outline-secondary'}
            aria-pressed={name === tab} onClick={() => { filters.set('tab', name); setParams(filters); }}>{name}</button>)}
      </nav>
      {tab === 'Subscription' && billing && id ? <Review superAdmin={superAdmin} id={id} back={() => setParams(filters)} /> :
        tab === 'Controls' && controls && id ? <BusinessControls key={id} id={id} /> :
        tab === 'Support' && support && id ? <Support key={id} admin shop={id} /> : tab === 'Activity' ? <Activity items={data.activity} /> : tab === 'Usage' && data.usage ?
        <MetricsList data={data.usage} /> : <dl className="admin-metrics">
          {Object.entries(data.overview).map(([key, value]) => <div key={key}><dt>{label(key)}</dt>
            <dd>{key === 'createdAtUtc' ? formatBusinessTime(value) : value || '—'}</dd></div>)}
        </dl>}
    </>}
  </>;
}
