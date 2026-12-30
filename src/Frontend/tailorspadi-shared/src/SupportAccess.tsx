import { defaultTimeZone } from './regional';
import { useEffect, useState, type FormEvent } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';

const areas = ['Orders', 'Customers and measurements', 'Payments', 'Production', 'Staff', 'Business settings'];
type Grant = {
  id: string; email: string; reason: string; requestedAtUtc: string; status: string; areas: string[];
  expiresAtUtc?: string; closedAtUtc?: string; approvedAtUtc?: string; reads: { detail: string; createdAtUtc: string }[];
};
const when = (instant: string) => new Date(instant).toLocaleString('en-GB', { timeZone: defaultTimeZone });

function Lookup({ grant, url, refresh }: { grant: Grant; url: string; refresh: () => void }) {
  const { api } = useAuth();
  const [area, setArea] = useState(grant.areas[0]);
  const view = useMutation({
    gcTime: 0,
    mutationFn: async (key: string) => (await api.post<{ fields: Record<string, string> }>(url + '/' + grant.id + '/view', { area, key })).data,
    onSettled: refresh,
  });
  useEffect(() => {
    const clear = () => { if (document.hidden) view.reset(); };
    const hide = () => view.reset();
    document.addEventListener('visibilitychange', clear);
    window.addEventListener('offline', hide);
    window.addEventListener('pagehide', hide);
    return () => {
      document.removeEventListener('visibilitychange', clear);
      window.removeEventListener('offline', hide);
      window.removeEventListener('pagehide', hide);
    };
  }, [view.reset]);
  return <form onSubmit={event => {
    event.preventDefault();
    view.mutate(String(new FormData(event.currentTarget).get('key') ?? ''));
  }}>
    <p>Read only. The owner can see every record you view.</p>
    <label>Approved area<select value={area} onChange={event => { view.reset(); setArea(event.target.value); }}>
      {grant.areas.map(value => <option key={value}>{value}</option>)}
    </select></label>
    {area !== 'Business settings' && <label>{area === 'Staff' ? 'Staff ID' :
      area === 'Customers and measurements' ? 'Walk-in phone, email or order number' : 'Order number'}
      <input name="key" required maxLength={100} key={area} autoComplete="off" onChange={() => view.reset()} /></label>}
    <button disabled={view.isPending}>View record</button>
    {view.error && <p role="alert">{toProblem(view.error).title}</p>}
    {view.data && <div className="support-record">
      <dl>{Object.entries(view.data.fields).map(([key, value]) => <div key={key}><dt>{key}</dt><dd>{value}</dd></div>)}</dl>
      <button type="button" onClick={() => view.reset()}>Close record</button>
    </div>}
  </form>;
}

export function GrantPanel({ admin, shop, base }: { admin: boolean; shop?: string; base: string }) {
  const { api, session } = useAuth();
  const url = base + '/access';
  const history = useQuery<Grant[]>({
    queryKey: [url, session?.user.id, shop], gcTime: 0, staleTime: 0, retry: false,
    refetchInterval: query => query.state.data?.some(row => row.status === 'Active') ? 5000 : 15000,
    queryFn: async ({ signal }) => (await api.get<Grant[]>(url, { params: { shop }, signal })).data,
  });
  const change = useMutation({
    mutationFn: async ({ id, input }: { id?: string; input: object }) => api.post(url + '/' + id, input),
    onSettled: async () => { await history.refetch(); },
  });
  const [now, setNow] = useState(Date.now);
  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(timer);
  }, []);
  function approve(event: FormEvent<HTMLFormElement>, id: string) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    if (window.confirm('Allow this administrator to read the selected areas for the chosen duration?')) {
      change.mutate({ id, input: { action: 'approve', areas: data.getAll('area'), minutes: Number(data.get('minutes')) } });
    }
  }
  const rows = history.data ?? [];
  const active = (row: Grant) => row.status === 'Active' && !!row.expiresAtUtc && Date.parse(row.expiresAtUtc) > now;
  return <section>
    <h3>Temporary access</h3>
    <p>Access ends automatically. A new request needs separate approval.</p>
    <button onClick={() => void history.refetch()}>Refresh access</button>
    {change.error && <p role="alert">{toProblem(change.error).title}</p>}
    {history.error ? <p role="alert">{toProblem(history.error).title}</p> : !history.data ? <p>Loading access history…</p> : <>
      {admin && !rows.some(row => active(row) || row.status === 'Pending') && <form onSubmit={event => {
        event.preventDefault();
        change.mutate({ id: shop, input: { reason: new FormData(event.currentTarget).get('reason') } });
      }}>
        <label>Reason for access<textarea required maxLength={500} name="reason" /></label>
        <button disabled={change.isPending}>Request read-only access</button>
      </form>}
      {!rows.length && <p>No access requests yet.</p>}
      {rows.map(row => <article key={row.id}>
        <strong>{row.email} · {row.status === 'Active' && !active(row) ? 'Expired' : row.status}</strong>
        <p>Requested {when(row.requestedAtUtc)}</p><p>{row.reason}</p>
        {row.approvedAtUtc && <p>Approved {when(row.approvedAtUtc)} · {row.areas.join(', ')}</p>}
        {row.expiresAtUtc && <p>Expiry {when(row.expiresAtUtc)}</p>}
        {row.closedAtUtc && <p>Ended {when(row.closedAtUtc)}</p>}
        {!admin && row.status === 'Pending' && <form onSubmit={event => approve(event, row.id)}>
          <fieldset><legend>Choose areas to share</legend>
            {areas.map(value => <label key={value}><input type="checkbox" name="area" value={value} /> {value}</label>)}
          </fieldset>
          <label>Access duration<select name="minutes">
            <option value="30">30 minutes</option><option value="60">1 hour</option>
            <option value="240">4 hours</option><option value="1440">24 hours</option>
          </select></label>
          <button disabled={change.isPending}>Approve selected areas</button>
          <button type="button" disabled={change.isPending} onClick={() => change.mutate({ id: row.id, input: { action: 'decline' } })}>Decline</button>
        </form>}
        {active(row) && (admin ? now - history.dataUpdatedAt > 12000 ?
          <p role="alert">Refresh access to confirm this session.</p> : <Lookup url={url} grant={row} refresh={() => void history.refetch()} /> :
          <button disabled={change.isPending} onClick={() => change.mutate({ id: row.id, input: { action: 'revoke' } })}>Revoke access</button>)}
        {row.reads.length > 0 && <details><summary>Records viewed ({row.reads.length})</summary>
          {row.reads.map((read, index) => <p key={index}>{read.detail} · {when(read.createdAtUtc)}</p>)}</details>}
      </article>)}
    </>}
  </section>;
}
