import { useBusinessAccess, useAccessKey } from 'tailorspadi-shared';
import { Link, useSearchParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { dateLabel, stages, toProblem, useAuth } from 'tailorspadi-shared';

interface Queue {
  urgentOrders: number;
  tracking: boolean;
  reminders: Record<string, number>;
  rows: {
    orderId: string; number: string; name: string; customer: string; wearer: string;
    stage: string; due?: string; reminder?: string; blocker?: string; urgent: boolean;
  }[];
}

export default function Workshop() {
  const can = useBusinessAccess();
  const scope = useAccessKey();
  const { api, session } = useAuth();
  const [params, setParams] = useSearchParams();
  const archived = params.has('archived');
  const page = Number(params.get('page')) || 1;
  const query = useQuery({
    queryKey: ['orders', session?.user.id, 'workshop', params.toString(), scope],
    queryFn: async ({ signal }) => (await api.get<Queue>('/backoffice/orders/workshop', { params, signal })).data,
    staleTime: 0,
  });
  function filter(key: string, value: string) {
    const next = new URLSearchParams(params);
    next.delete('page');
    if (value) next.set(key, value);
    else next.delete(key);
    return '?' + next.toString();
  }

  return <section className="order-page">
    <div className="order-heading">
      <h1>Workshop</h1>
      {can('AssignWork') && <Link className="page-action" to="/backoffice/tasks?all=1">Manage assignments</Link>}
      {can('ViewOrders') && <Link className="page-action" to="/backoffice/orders">All orders</Link>}
    </div>
    <nav aria-label="Workshop views" className="order-heading">
      <Link className={archived ? 'page-action' : 'studio-primary'} aria-current={!archived ? 'page' : undefined} to="/backoffice/workshop">Active work</Link>
      <Link className={archived ? 'studio-primary' : 'page-action'} aria-current={archived ? 'page' : undefined} to="?archived=true">Archive</Link>
    </nav>
    {!archived && <div className="order-panel">
      <h2>Production due</h2>
      <p>Shop totals include blocked work. Choose a group to reset filters. Upcoming covers days two to seven.</p>
      <div className="order-heading">
        {['Overdue', 'Today', 'Tomorrow', 'Upcoming'].map(label => {
          const selected = params.get('reminder') === label;
          return <Link key={label} className={selected ? 'studio-primary' : 'page-action'}
            to={selected ? filter('reminder', '') : '?reminder=' + label}>{label} · {query.data?.reminders[label] ?? 0}</Link>;
        })}
      </div>
    </div>}
    <form key={params.toString()} className="order-panel" onSubmit={e => {
      e.preventDefault();
      const next = new URLSearchParams();
      if (archived) next.set('archived', 'true');
      if (params.has('reminder')) next.set('reminder', params.get('reminder')!);
      new FormData(e.currentTarget).forEach((value, key) => {
        if (String(value).trim()) next.set(key, String(value).trim());
      });
      setParams(next);
    }}>
      <label>Customer, phone, wearer, order or garment number
        <input type="search" name="search" maxLength={160} defaultValue={params.get('search') ?? ''} />
      </label>
      <div className="studio-fields">
        <label>Stage<select name="stage" defaultValue={params.get('stage') ?? ''}>
          <option value="">All stages</option>
          {(archived ? ['Collected or delivered', 'Declined', 'Cancelled', 'Alterations'] :
            ['Pending', ...stages.slice(0, -1), 'Alterations']).map(stage => <option key={stage}>{stage}</option>)}
        </select></label>
        <label>Due date<input type="date" name="date" defaultValue={params.get('date') ?? ''} /></label>
      </div>
      {query.data?.tracking && <label className="design-check">
        <input type="checkbox" name="owing" value="true" defaultChecked={params.has('owing')} />Outstanding balance
      </label>}
      <label className="design-check"><input type="checkbox" name="urgent" value="true" defaultChecked={params.has('urgent')} />Urgent only</label>
      <div className="order-heading">
        <button className="studio-primary">Apply filters</button>
        <Link className="page-action" to={archived ? '?archived=true' : '/backoffice/workshop'}>Clear filters</Link>
      </div>
    </form>
    {query.isPending && <p role="status">Loading garments…</p>}
    {query.isError && <p role="alert">{toProblem(query.error).title} <button onClick={() => void query.refetch()}>Retry</button></p>}
    {query.data?.rows.length === 0 && <p role="status">No garments match this view.</p>}
    {query.isSuccess && query.data.rows.slice(0, 20).map((row, i) => {
      const content = <>
        <div className="order-heading">
          <strong>{row.urgent && 'Urgent · '}{row.name}</strong>
          <span className="order-status">{row.stage}</span>
        </div>
        <p>{row.number} · {row.customer}{row.wearer !== row.customer && ' · For ' + row.wearer}</p>
        {row.due && <strong>{row.reminder || 'Due'} · {dateLabel(row.due)}</strong>}
        {row.blocker && <span className="order-status" data-status="Pending">{row.blocker}</span>}
      </>;
      return can('ViewOrders') ?
        <Link className="order-panel d-block" key={row.number + i} state={{ workshop: params.toString() }} to={'/backoffice/orders/' + row.orderId}>{content}</Link> :
        <article className="order-panel d-block" key={row.number + i}>{content}</article>;
    })}
    <nav className="order-heading" aria-label="Workshop pages">
      {page > 1 && <Link className="page-action" to={filter('page', String(page - 1))}>Previous</Link>}
      {query.data && query.data.rows.length > 20 && <Link className="page-action" to={filter('page', String(page + 1))}>Next</Link>}
    </nav>
  </section>;
}
