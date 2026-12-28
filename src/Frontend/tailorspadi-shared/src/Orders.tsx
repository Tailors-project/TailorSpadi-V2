import { useBusinessAccess, useAccessKey } from './businessAccess';
import { convertLength, fabricLabel, useMeasurementSettings, type Unit } from './measurements';
import { FulfillmentSettings } from './FulfillmentOptions';
import type { Fabric } from './GarmentPreparation';
import { lazy, Suspense, useState } from 'react';
import { Link, useLocation, useParams, useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';
import { OrderContact } from './OrderContact';

export interface OrderSummary {
  id: string;
  number: string;
  customerName: string;
  status: 'Pending' | 'Accepted' | 'Declined' | 'Cancelled';
  quantity: number;
  total: number;
  currency: string;
  deliveryFee?: number;
  submittedAtUtc: string;
}

const DesignPhotos = lazy(async () => ({ default: (await import('./DesignPhotos')).DesignPhotos }));
const Designs = lazy(() => import('./Designs'));
const Documents = lazy(() => import('./Documents'));
const OrderChanges = lazy(() => import('./OrderChanges'));
const GarmentPreparation = lazy(() => import('./GarmentPreparation'));

export interface Preparation {
  wearer: string;
  fabricProvider: string;
  measurementGuide?: string;
  requiredMeasurements: string[];
  measurements: Record<string, number>;
  unit: Unit | null;
  receivedAtUtc?: string;
  fabric?: Fabric;
}

export interface Item extends Preparation {
  photos?: string[];
  quoteNotes?: string;
  styleId?: string;
  fabricPrice?: number;
  name: string;
  quantity: number;
  price: number;
  productionDays: number | null;
  instructions: string;
  options: Record<string, string>;

}

export interface OrderDetails {
  fulfillment: import('./Fulfillment').FulfillmentState;
  payments?: import('./Payments').PaymentView;
  progress: string;
  urgent: boolean;
  alterations: { id: string; garment: number; work: string; photos: string[]; status: string;
    due?: string; charge: number; active: boolean; externalAgreement: boolean }[];
  subtotal: number;
  charges: number;
  discount: number;
  walkInId?: string;
  order: OrderSummary;
  phone: string;
  email: string;
  walkIn: boolean;
  preferredDate: string | null;
  items: Item[];
  revision: number;
  garments: { number: string; itemIndex: number; completionDate: string | null; preparation?: Preparation;
    stage: string; started: boolean; fulfilled: boolean; cancelled: boolean; onHold: boolean; instructions?: string }[];
  history: { status: string; atUtc: string; by?: string; reason?: string; garment?: number;
    date?: string; previousDate?: string; amount: number; offerId?: string; previous?: { wearer: string; unit: string; values: Record<string, number>; required: string[]; guide?: string } }[];
  declineReason: string | null;
}

const day = new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium', timeZone: 'Africa/Lagos' });
export const dateLabel = (value: string) => day.format(new Date(value));
export const price = (value: number) => value.toLocaleString('en-NG', { style: 'currency', currency: 'NGN', minimumFractionDigits: 0, maximumFractionDigits: 2 });
const statusLabel = { Pending: 'Pending approval', Accepted: 'Accepted', Declined: 'Declined', Cancelled: 'Cancelled' };

export function shopToday() {
  return new Intl.DateTimeFormat('sv-SE', { timeZone: 'Africa/Lagos' }).format(new Date());
}

function suggestedDate(days: number | null) {
  if (days === null) return '';
  const date = new Date(shopToday());
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

export function Orders({ management = false, designs = false, documents = false }: {
  management?: boolean; designs?: boolean; documents?: boolean;
}) {
  const path = management ? '/backoffice/orders' : '/customer/orders';
  const { id } = useParams();
  if (documents) return <Suspense fallback={<p role="status">Loading documents…</p>}>
    <Documents management={management} path={path} />
  </Suspense>;
  if (designs) return <Suspense fallback={<p role="status">Loading designs…</p>}><Designs management={management} /></Suspense>;
  return id ? <OrderDetail key={id} id={id} path={path} management={management} />
    : <OrderList path={path} management={management} />;
}

function OrderList({ path, management }: { path: string; management: boolean }) {
  const can = useBusinessAccess();
  const { api, session } = useAuth();
  const [params] = useSearchParams();
  const page = Math.max(1, Number.parseInt(params.get('page') ?? '', 10) || 1);
  const query = useQuery({
    queryKey: ['orders', session?.user.id, path, page],
    queryFn: async ({ signal }) => (await api.get<OrderSummary[]>(path, { params: { page }, signal })).data,
    staleTime: 0,
  });
  return (
    <section className="order-page">
      <div className="order-heading">
        <h1>{management ? 'Orders' : 'My orders'}</h1>
        {management ? can('CreateWalkIns') && can('ViewCustomers') && <Link className="studio-primary" to={path + '/new'}>New walk-in order</Link>
          : <Link className="page-action page-back" to="/customer">My account</Link>}
      </div>
      <div className="order-heading">
        <Link className="page-action" to={path + '/designs'}>Custom designs and quotes</Link>
        {management && can('ViewWorkshop') && <Link className="page-action" to="/backoffice/workshop">Workshop</Link>}
        {!management && <Link className="solid-action" to={path + '/designs/new'}>Request a design</Link>}
      </div>
      {management && can('EditBusinessSettings') && <FulfillmentSettings />}
      {query.isPending && <p role="status">Loading orders...</p>}
      {query.isError && <p role="alert">{toProblem(query.error).title} <button onClick={() => void query.refetch()}>Retry</button></p>}
      {query.data?.length === 0 && <div className="order-panel">
        <h2>{page === 1 ? 'No orders yet' : 'No more orders'}</h2>
        {page === 1 && (management ? <p>Online and walk-in orders will appear here.</p>
          : <Link className="page-action" to="/styles">Browse styles</Link>)}
      </div>}
      {query.data?.slice(0, 20).map(order => (
        <Link className="order-panel order-heading" key={order.id} to={path + '/' + order.id}>
          <div>
            <strong>{management ? order.customerName : order.number}</strong>
            <div>{management && order.number + ' · '}{dateLabel(order.submittedAtUtc)} · {order.quantity} {order.quantity === 1 ? 'garment' : 'garments'}</div>
          </div>
          <span className="order-status" data-status={order.status}>{statusLabel[order.status]}</span>
          <strong>{price(order.total)}</strong>
        </Link>
      ))}
      <nav className="order-heading" aria-label="Order pages">
        {page > 1 && <Link className="page-action" to={'?page=' + (page - 1)}>Previous</Link>}
        {query.data && query.data.length > 20 && <Link className="page-action" to={'?page=' + (page + 1)}>Next</Link>}
      </nav>
    </section>
  );
}

function OrderDetail({ path, id, management }: { path: string; id: string; management: boolean }) {
  const scope = useAccessKey();
  const { api, session } = useAuth();
  const query = useQuery({
    queryKey: ['orders', session?.user.id, path, id, scope],
    gcTime: 0,
    queryFn: async ({ signal }) => (await api.get<OrderDetails>(path + '/' + id, { signal })).data,
    staleTime: 0,
  });
  return (
    <section className="order-page">
      <Link className="page-action page-back" to={path}>All orders</Link>
      {query.isPending && <p role="status">Loading order...</p>}
      {query.isError && <p role="alert">{toProblem(query.error).title} <button onClick={() => void query.refetch()}>Retry</button></p>}
      {query.isSuccess && <OrderRecord details={query.data} management={management} />}
    </section>
  );
}

function OrderRecord({ details, management }: { details: OrderDetails; management: boolean }) {
  const can = useBusinessAccess();
  const { state } = useLocation();
  const { order, items, preferredDate, garments, history, revision } = details;
  const { api } = useAuth();
  const client = useQueryClient();
  const settings = useMeasurementSettings(management).data;
  const [selected, setEditing] = useState<number | null>(null);
  const editing = selected !== null && order.status === 'Accepted' && !garments[selected]?.cancelled &&
    !garments[selected]?.fulfilled && !garments[selected]?.onHold ? selected : null;
  const [outcomes, setOutcomes] = useState<string[]>([]);
  const [changeError, setChangeError] = useState('');
  const away = new Map(details.fulfillment.attempts.filter(row => row.away)
    .flatMap(row => row.garments.map(index => [index, row.status === 'Failed' ? 'Delivery failed' : 'In transit'] as const)));
  const progress = details.progress === 'Ready for collection' && away.size
    ? [...new Set(away.values())].join(' / ') : details.progress;
  const pending = order.status === 'Pending';
  const reviewing = management && can('ReviewRequests') && pending;
  const [declining, setDeclining] = useState(false);
  const [reason, setReason] = useState('');
  const [dates, setDates] = useState(() => {
    if (!reviewing) return [];
    const defaults = items.map(item => suggestedDate(item.productionDays));
    return garments.map(garment => defaults[garment.itemIndex]);
  });
  const today = shopToday();
  const review = useMutation({
    mutationFn: () => api.post('/backoffice/orders/' + order.id + (declining ? '/decline' : '/accept'),
      declining ? { reason, revision } : { completionDates: dates, revision }),
    onSettled: () => client.invalidateQueries({ queryKey: ['orders'] }),
  });
  return (
    <>
      <div className="order-heading">
        <h1>{order.number}</h1>
        <span role="status" className="order-status" data-status={order.status}>{statusLabel[order.status]}</span>
      </div>
      <p>{details.walkIn ? 'Walk-in' : 'Online'} · {history.filter(event => !event.by).map(event => event.status + ' ' + dateLabel(event.atUtc)).join(' · ')}</p>
      <OrderContact details={details} management={management} />
      {order.status === 'Accepted' && <div className="order-heading">
        <strong>{details.urgent && 'Urgent · '}{progress}</strong>
        {management && can('ViewWorkshop') && <Link className="page-action" to={'/backoffice/workshop?' + (state?.workshop ?? '')}>Workshop</Link>}
      </div>}
      {(!management || (can('PrintOrders') && can('ViewCustomers'))) && garments.some(row => row.completionDate) &&
        <Link className="page-action" to={(management ? '/backoffice/orders/' : '/customer/orders/') + order.id + '/documents'}>
          {management ? 'Print documents and labels' : 'Order confirmation and PDF'}
        </Link>}
      {preferredDate && <p>Preferred completion · {dateLabel(preferredDate)}</p>}
      {garments.length > 1 && <a className="page-action" href="#order-total">Skip to order total and actions</a>}
      {details.declineReason && <p className="order-panel">Reason for declining · {details.declineReason}</p>}
      {pending && !management && <p>Your tailor will review the order and confirm completion dates.</p>}
      <form onSubmit={event => { event.preventDefault(); if (reviewing) review.mutate(); }}>
        {garments.map(({ number: label, itemIndex, completionDate, preparation, cancelled, onHold, instructions, stage, started, fulfilled }, index) => {
          const item = items[itemIndex];
          const active = !cancelled && !fulfilled && order.status !== 'Declined' && order.status !== 'Cancelled';
          const current = preparation ?? { ...item, wearer: item.wearer || order.customerName };
          const unit = settings?.unit ?? current.unit ?? 'in';
          const missing = current.requiredMeasurements.filter(field =>
            !Object.keys(current.measurements).some(name => name.toLowerCase() === field.toLowerCase()));
          return (
            <section key={label} className="order-panel">
              <div className="order-heading">
                <small>{label}</small>
                {!cancelled && completionDate && <span className="order-status">{away.get(index) ?? stage}</span>}
              </div>
              <div className="order-heading"><h2>{item.name}</h2><strong>{price(item.price)}</strong></div>
              {Object.entries(item.options).map(([key, value]) => <p key={key}>{key} · {value}</p>)}
              {cancelled && <p className="order-status" data-status="Cancelled">Garment cancelled</p>}
              {onHold && <p className="order-status" data-status="Pending">Cancellation requested · Work paused</p>}
              {(instructions || item.instructions) && <p>{instructions || item.instructions}</p>}
              {item.quoteNotes && <p>Quote notes · {item.quoteNotes}</p>}
              {!!item.photos?.length && (!index || garments[index - 1].itemIndex !== itemIndex) &&
                <Suspense fallback={<p>Loading references…</p>}><DesignPhotos photos={item.photos} /></Suspense>}
              <p>For {current.wearer} · {fabricLabel(current.fabricProvider)}</p>
              {item.fabricPrice != null && <p>Sewing {price(item.price - item.fabricPrice)} · Fabric {price(item.fabricPrice)}</p>}
              {current.receivedAtUtc ? <p>Fabric received · {new Date(current.receivedAtUtc).toLocaleString('en-GB', { timeZone: 'Africa/Lagos' })}</p>
                : active && current.fabricProvider === 'customer' && <p>Awaiting customer fabric</p>}
              {current.measurementGuide && <p>{current.measurementGuide}</p>}
              {Object.entries(current.measurements).map(([key, value]) =>
                <span className="order-measure" key={key}>{key} · {convertLength(value, current.unit ?? unit, unit)} {unit}</span>)}
              {active && missing.length > 0 && <p>Measurements pending · {missing.join(', ')}</p>}
              {!cancelled && completionDate && <strong>Due {dateLabel(completionDate)}</strong>}
              {management && can('EditOrders') && !away.has(index) && !fulfilled && !onHold && !cancelled && order.status === 'Accepted' && (editing === index ?
                <Suspense fallback={<p role="status">Loading garment...</p>}>
                  <GarmentPreparation started={started} online={!details.walkIn} key={revision} orderId={order.id} revision={revision} index={index}
                    original={item} current={current} settings={settings} close={() => setEditing(null)} />
                </Suspense> :
                <button type="button" disabled={editing !== null} onClick={() => setEditing(index)}>Edit measurements and fabric</button>)}
              {reviewing && !declining && <>
                <label>Completion date for garment {index + 1}
                  <input required type="date" min={today} value={dates[index]} disabled={review.isPending}
                    onChange={e => setDates(dates.map((date, i) => i === index ? e.target.value : date))} />
                </label>
                {index === 0 && dates.length > 1 && <button type="button" disabled={!dates[0] || review.isPending}
                  onClick={() => setDates(dates.map(() => dates[0]))}>Apply date to all garments</button>}
              </>}
            </section>
          );
        })}
        {!!order.deliveryFee && <p>Delivery · {price(order.deliveryFee)}</p>}
        {details.discount > 0 && <p>Discount · −{price(details.discount)}</p>}
        {details.charges > 0 && <p>Extra charges · {price(details.charges)}</p>}
        <div className="order-heading" id="order-total" tabIndex={-1}><strong>Order total</strong><strong>{price(order.total)}</strong></div>
        {reviewing && <div className="order-panel">
          {declining && <label>Reason shown to the customer
            <textarea autoFocus required maxLength={500} value={reason} onChange={e => setReason(e.target.value)} />
          </label>}
          {review.isError && <p role="alert">{toProblem(review.error).title}</p>}
          <div className="order-heading">
            <button className="studio-primary" disabled={review.isPending}>
              {review.isPending ? 'Saving...' : declining ? 'Confirm decline' : 'Accept order'}
            </button>
            <button type="button" disabled={review.isPending} onClick={() => { review.reset(); setDeclining(!declining); }}>
              {declining ? 'Cancel' : 'Decline order'}
            </button>
          </div>
        </div>}
      </form>
      <div aria-live="polite">{outcomes.map(message => <p key={message}>{message}</p>)}</div>
      {changeError && <p role="alert">{changeError}</p>}
      {editing === null && !review.isPending && <Suspense fallback={<p role="status">Loading order actions…</p>}>
        <OrderChanges outcomes={setOutcomes} report={message => { setChangeError(message); setOutcomes([]); }} key={revision} details={details} management={management} />
      </Suspense>}
    </>
  );
}
