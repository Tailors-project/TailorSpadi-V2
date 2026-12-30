import { defaultTimeZone } from './regional';
import { useEffect } from 'react';
import { Link, NavLink, useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';

interface Inbox {
  unread: number;
  emailEnabled: boolean;
  hasMore: boolean;
  items: { id: string; message: string; path: string; readAtUtc: string | null; createdAtUtc: string }[];
}

const time = () => new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium', timeStyle: 'short', timeZone: defaultTimeZone });

export function useShopEvents(listen: boolean, access = false) {
  const { session, accessToken } = useAuth();
  const client = useQueryClient();
  const user = session?.user.id;
  const shop = session?.tenant?.subdomain;
  useEffect(() => {
    if (!listen || !user || !accessToken) return;
    let closed = false;
    let stop: (() => void) | undefined;
    const sync = () => {
      if (!closed && !access) void client.invalidateQueries({ queryKey: ['work', shop, user] });
      if (!closed) void client.invalidateQueries({ queryKey: [access ? 'staff-access' : 'notifications', shop, user] });
    };
    void import('@microsoft/signalr').then(({ HubConnectionBuilder, HttpTransportType, LogLevel }) => {
      if (closed) return;
      const connection = new HubConnectionBuilder()
        .withUrl('/api/notifications/hub', {
          transport: HttpTransportType.LongPolling,
          accessTokenFactory: accessToken,
        })
        .configureLogging(LogLevel.None)
        .withAutomaticReconnect()
        .build();
      connection.on(access ? 'AccessChanged' : 'InboxChanged', sync);
      if (access || session?.role === 'TenantOwner') {
        connection.on('DashboardChanged', () => {
          if (!closed && !document.hidden) void client.invalidateQueries({ queryKey: ['dashboard', shop, user] });
        });
      }
      connection.onreconnected(sync);
      connection.onclose(sync);
      stop = () => void connection.stop();
      return connection.start().then(sync);
    }).catch(sync);
    return () => {
      closed = true;
      stop?.();
    };
  }, [listen, client, shop, user, accessToken, access, session?.role]);
}

function useInbox(page: number, listen = false) {
  const { api, session } = useAuth();
  const user = session?.user.id;
  const shop = session?.tenant?.subdomain;
  useShopEvents(listen);
  return useQuery({
    queryKey: ['notifications', shop, user, page],
    queryFn: async ({ signal }) => (await api.get<Inbox>('/notifications', { signal, params: { page } })).data,
    enabled: session?.scope === 'tenant',
    staleTime: 10_000,
    refetchInterval: listen ? 60_000 : false,
  });
}

export function NotificationLink({ management = false }: { management?: boolean }) {
  const { data } = useInbox(1, true);
  return <NavLink to={management ? '/backoffice/notifications' : '/customer/notifications'}
    title="Notifications" aria-label={'Notifications' + (data ? ', ' + data.unread + ' unread' : '')}>
    <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor"
      strokeLinecap="round" strokeLinejoin="round" strokeWidth="1.7">
      <path d="M5 10a7 7 0 0 1 14 0v3l2 4H3l2-4zM10 20q2 3 4 0" />
    </svg>
    {management && 'Notifications'}
    <span aria-live="polite">{data?.unread || ''}</span>
  </NavLink>;
}

type Action = { enabled: boolean } | { id?: string };

export function Notifications({ management = false }: { management?: boolean }) {
  const [params] = useSearchParams();
  const page = Math.max(1, Number.parseInt(params.get('page') ?? '', 10) || 1);
  const query = useInbox(page);
  const { data } = query;
  const { api } = useAuth();
  const client = useQueryClient();
  const update = useMutation({
    mutationFn: (action: Action) => 'enabled' in action
      ? api.put('/notifications/email', action)
      : api.post(action.id ? '/notifications/' + action.id + '/read' : '/notifications/read-all'),
    onSuccess: () => client.invalidateQueries({ queryKey: ['notifications'] }),
  });

  const pendingPreference = update.isPending && 'enabled' in update.variables
    ? update.variables.enabled : undefined;

  return <section className="order-page">
    <div className="order-heading">
      <h1>Notifications</h1>
      {data && <span role="status" className="order-status">{data.unread} unread</span>}
    </div>
    {query.isPending && <p role="status">Loading notifications…</p>}
    {query.isError && <p role="alert">{toProblem(query.error).title} <button onClick={() => void query.refetch()}>Retry</button></p>}
    {data && <>
      <div className="order-panel">
        <div className="order-heading">
          <label className="design-check">
            <input type="checkbox" checked={pendingPreference ?? data.emailEnabled} disabled={update.isPending}
              onChange={event => update.mutate({ enabled: event.target.checked })} />
            Email me order updates
          </label>
          {data.unread > 0 && <button disabled={update.isPending} onClick={() => update.mutate({})}>Mark all as read</button>}
        </div>
        {update.isError && <p role="alert">{toProblem(update.error).title}</p>}
      </div>
      {data.items.length === 0 && <p>{page === 1 ? 'Order and quotation updates will appear here.' : 'No more notifications.'}</p>}
      {data.items.map(item => {
        const local = item.path.startsWith(management ? '/backoffice/' : '/customer/');
        const mark = () => { if (!item.readAtUtc) update.mutate({ id: item.id }); };
        return <article className="order-panel" key={item.id}>
          <div className="order-heading">
            <time dateTime={item.createdAtUtc}>{time().format(new Date(item.createdAtUtc))} {defaultTimeZone}</time>
            {!item.readAtUtc && <span className="order-status">Unread</span>}
          </div>
          <div className="order-heading">
            {local ? <Link to={item.path} onClick={mark}><strong>{item.message}</strong></Link>
              : <a href={item.path} target="_blank" rel="noreferrer" onClick={mark}>{item.message} ↗</a>}
            {!item.readAtUtc && <button disabled={update.isPending} onClick={mark}>Mark as read</button>}
          </div>
        </article>;
      })}
      <nav className="order-heading" aria-label="Notification pages">
        {page > 1 && <Link className="page-action page-back" to={'?page=' + (page - 1)}>Newer</Link>}
        {data.hasMore && <Link className="page-action" to={'?page=' + (page + 1)}>Older</Link>}
      </nav>
    </>}
  </section>;
}
