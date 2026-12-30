import { useBusinessAccess, useAccessKey } from 'tailorspadi-shared';
import { useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { price, toProblem, useAuth } from 'tailorspadi-shared';

interface Settings {
  enabled: boolean;
  defaultPercent: number | null;
  version: number;
}

interface Dashboard {
  settings: Settings;
  summary?: {
    today: number; month: number; outstanding: number; customersOwing: number;
    rows: {
      id: string; customer: string; customerId: string; walkIn: boolean; number: string;
      paidToday: number; paidMonth: number; outstanding: number; excess: number;
    }[];
  };
}

const path = '/backoffice/orders/payments';

export default function PaymentDashboard() {
  const can = useBusinessAccess();
  const scope = useAccessKey();
  const { api, session } = useAuth();
  const [params] = useSearchParams();
  const page = Math.max(1, Number.parseInt(params.get('page') ?? '', 10) || 1);
  const query = useQuery({
    queryKey: ['orders', session?.user.id, 'payments', page, scope],
    queryFn: async ({ signal }) => (await api.get<Dashboard>(path, { signal, params: { page } })).data,
    staleTime: 0, gcTime: 0,
  });
  const summary = query.isSuccess ? query.data.summary : null;
  return <section className="order-page">
    <div className="order-heading">
      <h1>Payments</h1>
      {can('ViewOrders') && <Link className="page-action" to="/backoffice/orders">Open orders</Link>}
    </div>
    {query.isPending && <p role="status">Loading payments…</p>}
    {query.isError && <p role="alert">{toProblem(query.error).title} <button onClick={() => void query.refetch()}>Retry</button></p>}
    {can('EditBusinessSettings') && query.isSuccess && <Preferences key={query.data.settings.version} settings={query.data.settings} />}
    {summary && <>
      <div className="order-panel">
        <h2>Money received</h2>
        <div className="order-heading"><span>Today</span><strong>{price(summary.today)}</strong></div>
        <div className="order-heading"><span>This month</span><strong>{price(summary.month)}</strong></div>
        <div className="order-heading"><span>Outstanding balance</span><strong>{price(summary.outstanding)}</strong></div>
        <div className="order-heading"><span>Customers owing</span><strong>{summary.customersOwing}</strong></div>
      </div>
      <h2>Orders and alterations</h2>
      <p>Includes receipts this month and unpaid balances, even after collection. Open an order to record a payment.</p>
      {!summary.rows.length && <p>No matching orders on this page.</p>}
      {summary.rows.slice(0, 20).map(row => <article key={row.id} className="order-panel">
        <div className="order-heading">
          {can('ViewCustomers') ? <Link className="page-action" to={'/backoffice/customers/' + (row.walkIn ? 'walk-in' : 'member') + '/' + row.customerId}>
            {row.customer}
          </Link> : row.customer}
          {can('ViewOrders') ? <Link className="page-action" to={'/backoffice/orders/' + row.id}>{row.number}</Link> : row.number}
        </div>
        <p>Today · {price(row.paidToday)} · This month · {price(row.paidMonth)}</p>
        <strong>Outstanding · {price(row.outstanding)}</strong>
        {row.excess > 0 && <p>Settle {price(row.excess)} directly with the customer.</p>}
      </article>)}
      <nav className="order-heading" aria-label="Payment pages">
        {page > 1 && <Link className="page-action" to={'?page=' + (page - 1)}>Previous</Link>}
        {summary.rows.length > 20 && <Link className="page-action" to={'?page=' + (page + 1)}>Next</Link>}
      </nav>
    </>}
  </section>;
}

function Preferences({ settings }: { settings: Settings }) {
  const { api } = useAuth();
  const client = useQueryClient();
  const [enabled, setEnabled] = useState(settings.enabled);
  const [percent, setPercent] = useState(String(settings.defaultPercent ?? ''));
  const save = useMutation({
    mutationFn: () => api.put(path + '/settings', { enabled, defaultPercent: percent ? Number(percent) : null, version: settings.version }),
    onSettled: () => client.invalidateQueries({ queryKey: ['orders'] }),
  });
  return <details className="order-panel" open={!settings.enabled}>
    <summary>Payment tracking · {settings.enabled ? 'On' : 'Off'}</summary>
    <form onSubmit={event => {
      event.preventDefault();
      if (settings.enabled && !enabled && !window.confirm('Hide payments, history and balances for everyone in this shop? Your records will be kept.')) return;
      save.mutate();
    }}>
      <fieldset className="preparation" disabled={save.isPending}>
        <label className="design-check">
          <input type="checkbox" checked={enabled} onChange={e => setEnabled(e.target.checked)} />Track payments manually
        </label>
        {enabled && <>
          <label>Default deposit percentage (optional)
            <input type="number" min=".01" max="100" step=".01" placeholder="e.g. 50" value={percent} onChange={e => setPercent(e.target.value)} />
          </label>
          <small>Leave blank for no default. Applies to newly accepted orders. You can change the amount on each order.</small>
        </>}
        {save.isError && <p role="alert">{toProblem(save.error).title}</p>}
        <button className="studio-primary">Save payment settings</button>
      </fieldset>
    </form>
  </details>;
}
