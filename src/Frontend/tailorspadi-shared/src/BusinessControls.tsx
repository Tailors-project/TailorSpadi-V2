import { defaultTimeZone, formatMoney } from './regional';
import { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';
import { Support } from './Support';

type Restriction = { businessName: string; suspensionCategory?: string; suspensionReason?: string; suspensionEndsUtc?: string };
type Controls = Restriction & {
  version: string; status: string; super: boolean; categories: string[]; blocked: boolean;
  closureRequestedUtc?: string; obligations?: { pending: number; unfinished: number; balance: number };
};

function Reason({ data }: { data: Restriction }) {
  return <p>{data.suspensionCategory} · {data.suspensionReason}<br />
    {data.suspensionEndsUtc ? 'Ends ' + new Date(data.suspensionEndsUtc).toLocaleString('en-GB', { timeZone: defaultTimeZone }) : 'No end date set'}</p>;
}

export function RestrictionNotice() {
  const { api, session } = useAuth();
  const { data } = useQuery({
    queryKey: ['restriction', session?.user.id], gcTime: 0,
    queryFn: async () => (await api.get<Restriction | null>('/account/restriction')).data,
  });
  return data ? <section className="my-3"><h2>{data.businessName} is suspended</h2>
    <Reason data={data} /><Support appeal /></section> : null;
}

export function BusinessControls({ id }: { id?: string }) {
  const { api, session } = useAuth();
  const client = useQueryClient();
  const path = id ? '/admin/businesses/' + id + '/controls' : '/backoffice/settings';
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);
  const { data, error } = useQuery({
    queryKey: [path, session?.user.id, session?.tenant?.subdomain], gcTime: 0, retry: false,
    queryFn: async () => (await api.get<Controls>(path)).data,
  });
  if (error) return <p role="alert">{toProblem(error).title}</p>;
  if (!data) return <p>Loading business settings…</p>;
  const due = data.obligations;
  const actions = id ? [data.status === 'Suspended' ? 'reactivate' : 'suspend',
    ...(data.super && data.closureRequestedUtc ? ['decline'] : []), ...(data.super ? ['close'] : [])] :
    data.closureRequestedUtc ? [] : ['request'];
  const labels: Record<string, string> = { suspend: 'Suspend business', reactivate: 'Reactivate business',
    decline: 'Decline closure', close: 'Permanently close business', request: 'Request closure' };

  return <section className="py-3" style={{ overflowWrap: 'anywhere' }}>
    <h2>{id ? 'Business controls' : 'Business settings'}</h2>
    <p>{data.businessName} · {data.status}</p>
    {data.status === 'Suspended' && <Reason data={data} />}
    {data.closureRequestedUtc && <p>Closure requested on {new Date(data.closureRequestedUtc).toLocaleDateString('en-GB', { timeZone: defaultTimeZone })}. Awaiting Super Admin review.</p>}
    {due && <p>Pending orders: {due.pending} · Unfinished work: {due.unfinished} · Outstanding balance: {formatMoney(due.balance)}</p>}
    {message && <p role="status">{message}</p>}
    {data.status !== 'Deactivated' && actions.map(action =>
      <details className="my-3" key={data.version + action}>
        <summary>{labels[action]}</summary>
        <form className="d-grid gap-2 my-2" onSubmit={async event => {
          event.preventDefault();
          const form = new FormData(event.currentTarget);
          const until = form.get('until');
          setBusy(true);
          setMessage('');
          try {
            await api.post(path, { version: data.version, action, category: form.get('category'), reason: form.get('reason'),
              localUntil: until || null, confirm: form.has('confirm'),
              override: form.has('override'), balance: due?.balance });
            await client.invalidateQueries();
            setMessage('Business updated.');
          } catch (e) { setMessage(toProblem(e).title); }
          finally { setBusy(false); }
        }}>
          {action === 'suspend' && <>
            <label>Reason category<select className="form-select" name="category">{data.categories.map(c => <option key={c}>{c}</option>)}</select></label>
            <label>End date and time ({defaultTimeZone}, optional)<input className="form-control" type="datetime-local" name="until" /></label>
          </>}
          {id && <label>Reason<textarea className="form-control" name="reason" maxLength={200} required /></label>}
          {action === 'close' && data.blocked && <label><input type="checkbox" name="override" required /> Override unresolved obligations for the exceptional reason above</label>}
          {action === 'request' && due && (due.pending > 0 || due.unfinished > 0) && <p>Complete or cancel pending and unfinished work first.</p>}
          {(action === 'request' || action === 'close') && <label><input type="checkbox" name="confirm" required /> I acknowledge any outstanding balance. Closure permanently removes access, releases staff and learners and reserves the shop address. Records remain and no money moves.</label>}
          <button className="btn btn-outline-danger" disabled={busy || !!(due?.pending || due?.unfinished)}>{labels[action]}</button>
        </form>
      </details>)}
  </section>;
}
