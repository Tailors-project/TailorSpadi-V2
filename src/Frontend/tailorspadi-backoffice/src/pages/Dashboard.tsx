import { useQuery } from '@tanstack/react-query';
import { Link, useSearchParams } from 'react-router-dom';
import { dateLabel, price, shopToday, toProblem, useAccessKey, useAuth, useBusinessAccess } from 'tailorspadi-shared';
import { formatBusinessTime } from '../time';

type Summary = {
  from: string; to: string; tracking: boolean; team: boolean; figures: Record<string, number>;
  rows: { orderId?: string; label: string; date?: string; amount?: number }[];
};

const labels: Record<string, string> = {
  overdue: 'Overdue orders', pending: 'Pending approvals', blocked: 'Blocked tasks',
  accepted: 'Total orders', production: 'In production', ready: 'Ready garments', completed: 'Completed orders',
  value: 'Total order value', received: 'Payments received', outstanding: 'Outstanding balances', deposits: 'Deposits received',
  today: 'Due today', fittings: 'Upcoming fittings', collections: 'Expected collections', deliveries: 'Scheduled deliveries',
  unassigned: 'Unassigned tasks', workload: 'Staff workload', record: 'Record a payment',
};
const money = ['value', 'received', 'outstanding', 'deposits'];
const caption = (key: string) => labels[key] ?? key.replace('stage:', '');

export default function Dashboard() {
  const { api, session } = useAuth();
  const can = useBusinessAccess();
  const scope = useAccessKey();
  const storageKey = 'dashboard-period:' + session?.tenant?.subdomain + ':' + session?.user.id;
  const [params, setParams] = useSearchParams(sessionStorage.getItem(storageKey) ?? '');
  function selectPeriod(selection: Record<string, string>) {
    sessionStorage.setItem(storageKey, new URLSearchParams(selection).toString());
    setParams(selection);
  }
  const period = params.get('period') ?? 'month';
  const detail = params.get('detail');
  const from = params.get('from');
  const to = params.get('to');
  const today = shopToday();
  const query = useQuery({
    queryKey: ['dashboard', session?.tenant?.subdomain, session?.user.id, scope, period, from, to, detail],
    queryFn: async ({ signal }) => (await api.get<Summary>('/backoffice/orders/dashboard', {
      params: { period, from, to, detail }, signal,
    })).data,
    staleTime: 0, gcTime: 0, retry: false, refetchInterval: 30000, refetchOnWindowFocus: 'always',
  });
  const problem = query.isError ? toProblem(query.error) : null;
  const data = problem?.status === 401 || problem?.status === 403 ? undefined : query.data;
  const figures = data?.figures ?? {};
  function link(key?: string) {
    const next = new URLSearchParams(params);
    if (key) next.set('detail', key);
    else next.delete('detail');
    return '/backoffice?' + next.toString();
  }
  function format(key: string) {
    return money.includes(key) ? price(figures[key]) : figures[key].toLocaleString();
  }
  function section(title: string, keys: string[], hint: string) {
    const shown = keys.filter(key => Object.hasOwn(figures, key));
    if (!shown.length) return null;
    return <details open className="dashboard-section">
      <summary>{title}</summary>
      <p>{hint}</p>
      <div className="dashboard-tiles">{shown.map(key =>
        <Link key={key} to={link(key)} className={title === 'Needs attention' && figures[key] ? 'needs-action' : ''}>
          <span>{caption(key)}</span><strong>{format(key)}</strong>
        </Link>)}</div>
    </details>;
  }
  const record = data?.tracking && can('RecordPayments');
  const assign = data?.team && can('AssignWork');
  const quick = can('CreateWalkIns', 'EditCustomers', 'ManageCatalog') || record || assign;
  return <div className="dashboard">
    <div className="dashboard-bar">
      {!detail && <label>Dashboard period
        <select value={period} onChange={event => {
          const value = event.target.value;
          selectPeriod(value === 'custom' ? { period: value, from: data?.from ?? today, to: data?.to ?? today } : { period: value });
        }}>
          <option value="today">Today</option><option value="week">This week</option>
          <option value="month">This month</option><option value="year">This year</option>
          <option value="custom">Custom date range</option>
        </select>
      </label>}
      {detail && <Link to={link()}>← Back to dashboard</Link>}
      <button disabled={query.isFetching} onClick={() => void query.refetch()}>Refresh</button>
    </div>
    {!detail && period === 'custom' && <form className="dashboard-bar" key={from + '/' + to} onSubmit={event => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      selectPeriod({ period, from: String(fields.get('from')), to: String(fields.get('to')) });
    }}>
      <label>From<input type="date" required name="from" defaultValue={from ?? ''} max={today} /></label>
      <label>To<input type="date" required name="to" defaultValue={to ?? ''} max={today} /></label>
      <button>Apply dates</button>
    </form>}
    {query.isPending && <p role="status">Loading dashboard…</p>}
    {problem && <p role="alert">{problem.title}{data && ' Showing the last successful update.'}</p>}
    {data && <>
      <div className="dashboard-bar">
        <strong>{dateLabel(data.from)} – {dateLabel(data.to)}</strong>
        <small>Updated {formatBusinessTime(new Date(query.dataUpdatedAt).toISOString())}</small>
      </div>
      {detail ? <section className="dashboard-section">
        {Object.hasOwn(figures, detail) || detail === 'record' && record ? <>
          <h2>{caption(detail)} {detail !== 'record' && '· ' + format(detail)}</h2>
          {detail === 'record' && <p>Select an order to record a manual payment.</p>}
          {detail === 'workload' && <p>Each task counts once above. Primary and assistant responsibilities are listed separately.</p>}
          {['workload', 'blocked', 'unassigned'].includes(detail) && <Link to={'/backoffice/tasks?all=1&filter=' + detail}>Open workshop assignments</Link>}
          {!data.rows.length && <p>No matching records.</p>}
          {data.rows.map((row, index) => <div className="dashboard-line" key={index}>
            {row.orderId ? <Link to={'/backoffice/orders/' + row.orderId}>{row.label}</Link> : <span>{row.label}</span>}
            {row.date && <small>{dateLabel(row.date)}</small>}
            {row.amount != null && <strong>{price(row.amount)}</strong>}
          </div>)}
        </> : <p role="alert">This figure is unavailable.</p>}
      </section> : <>
        {quick && <nav aria-label="Quick actions" className="dashboard-shortcuts">
          {can('CreateWalkIns') && <Link to="/backoffice/orders/new">Create order</Link>}
          {can('EditCustomers') && <Link to="/backoffice/customers?new=1">Add customer</Link>}
          {record && <Link to={link('record')}>Record payment</Link>}
          {can('ManageCatalog') && <Link to="/backoffice/styles/create">Add style</Link>}
          {assign && <Link to="/backoffice/tasks?all=1">Assign work</Link>}
        </nav>}
        {section('Needs attention', ['overdue', 'pending', 'blocked'], 'Current, across all dates')}
        {section('Order overview', ['accepted', 'completed', 'production', 'ready'], 'Accepted and completed in the selected period. Production and ready counts are current.')}
        {section('Financial overview', money, 'Selected period, with balances at the end of the period')}
        {section('Upcoming activities', ['today', 'fittings', 'collections', 'deliveries'], 'From today, including garments awaiting collection')}
        {section('Workshop overview', ['unassigned', 'workload', ...Object.keys(figures).filter(key => key.startsWith('stage:'))], 'Current tasks and garments by stage')}
      </>}
    </>}
  </div>;
}
