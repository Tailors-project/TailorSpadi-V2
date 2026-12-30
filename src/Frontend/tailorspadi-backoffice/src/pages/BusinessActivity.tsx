import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { useAuth } from 'tailorspadi-shared';
import { formatBusinessTime } from '../time';

const labels: Record<string, string> = {
  'tenant.created': 'Business launched',
  'staff.role': 'Shared role updated',
  'staff.access': 'Employee access updated',
  'staff.invite': 'Staff invitation created',
  'staff.edit': 'Staff invitation updated',
  'staff.resend': 'Staff invitation resent',
  'staff.cancel': 'Staff invitation cancelled',
  'staff.accept': 'Staff invitation accepted',
  'staff.decline': 'Staff invitation declined',
  'staff.profile': 'Staff profile updated',
  'staff.photo': 'Staff photograph updated',
  'staff.deactivate': 'Employee deactivated',
  'staff.reactivate': 'Employee reactivated',
  'staff.remove': 'Employee removed',
  'staff.leave': 'Employee left voluntarily',
  'settings.tracking': 'Payment tracking changed',
  'membership.activated': 'Membership activated',
  'membership.deactivated': 'Membership deactivated',
  'production.stage': 'Production stage changed',
  'payment.deposit': 'Deposit request updated',
  'payment.recorded': 'Payment recorded',
  'payment.corrected': 'Payment corrected',
};

type Activity = {
  id: string;
  createdAtUtc: string;
  actor: string;
  action: string;
  detail: string;
  recordId: string | null;
  previousValue: string | null;
  newValue: string | null;
};

export default function BusinessActivity() {
  const { api, session } = useAuth();
  const [params, setParams] = useState({ search: '', category: '', page: 1 });
  const query = useQuery({
    queryKey: ['activity', session?.tenant?.subdomain, session?.user.id, params],
    queryFn: async ({ signal }) =>
      (await api.get<{ items: Activity[]; hasMore: boolean }>('/tenant/activity', { params, signal })).data,
    staleTime: 0, gcTime: 0,
  });
  const { items = [], hasMore } = query.data ?? {};

  return <section className="order-page">
    <h1 className="mb-3">Business activity</h1>
    <form className="d-flex flex-wrap gap-2 align-items-end mb-3" onSubmit={event => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      setParams({ search: String(fields.get('search')).trim(), category: String(fields.get('category')), page: 1 });
    }}>
      <label className="flex-grow-1">Name or order number
        <input className="form-control" type="search" name="search" maxLength={100} />
      </label>
      <label>Category
        <select name="category" className="form-select">
          <option value="">All activity</option>
          <option value="business">Business settings</option>
          <option value="membership">Memberships</option>
          <option value="production">Production</option>
          <option value="payments">Payments</option>
        </select>
      </label>
      <button className="studio-primary" type="submit">Search</button>
      <button type="reset"
        onClick={() => setParams({ search: '', category: '', page: 1 })}>Clear</button>
    </form>
    {query.isPending ? <p role="status">Loading activity…</p>
      : query.isError ? <p role="alert">Could not load activity. <button type="button"
        onClick={() => void query.refetch()}>Retry</button></p>
      : items.length === 0 ? <p role="status">No matching activity.</p>
      : <ol className="list-group list-group-flush">
        {items.map(item => <li key={item.id} className="list-group-item text-break py-3">
          <div className="d-flex justify-content-between gap-2 flex-wrap">
            <strong>{labels[item.action]}</strong>
            <time className="text-body-secondary" dateTime={item.createdAtUtc}>{formatBusinessTime(item.createdAtUtc)}</time>
          </div>
          <div>{item.actor} · {item.detail || (item.action === 'settings.tracking' ? 'Shop settings' : item.recordId)}</div>
          {item.newValue && <div>{item.previousValue && <>{item.previousValue} → </>}{item.newValue}</div>}
        </li>)}
      </ol>}
    {(params.page > 1 || hasMore) && <nav className="d-flex align-items-center gap-2 mt-3" aria-label="Activity pages">
      <button disabled={params.page === 1}
        onClick={() => setParams({ ...params, page: params.page - 1 })}>Previous</button>
      <span>Page {params.page}</span>
      <button disabled={!hasMore}
        onClick={() => setParams({ ...params, page: params.page + 1 })}>Next</button>
    </nav>}
  </section>;
}
