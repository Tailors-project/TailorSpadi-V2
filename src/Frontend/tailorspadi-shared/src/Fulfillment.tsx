import { defaultTimeZone } from './regional';
import { useBusinessAccess } from './businessAccess';
import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';
import { dateLabel, price, shopToday, type OrderDetails } from './Orders';

interface Attempt {
  id: string;
  garments: number[];
  atUtc: string;
  status: string;
  away: boolean;
  fee: number;
  address?: string;
  courier?: string;
  phone?: string;
  tracking?: string;
  expected?: string;
  collector?: string;
  failure?: string;
  closedAtUtc?: string;
}

export interface FulfillmentState {
  method: string;
  pickup: boolean;
  delivery: boolean;
  address?: string;
  approval?: string;
  fee?: number;
  attempts: Attempt[];
  canDispatch: boolean;
}

type Send = (action: string, body?: object) => void;
const local = (date: string) => new Date(date).toLocaleString('en-GB', { timeZone: defaultTimeZone });

export default function Fulfillment({ details, management, report }: {
  details: OrderDetails; management: boolean; report: (message: string) => void;
}) {
  const { api } = useAuth();
  const client = useQueryClient();
  const { order, garments, fulfillment: state, revision } = details;
  const path = (management ? '/backoffice/orders/' : '/customer/orders/') + order.id + '/fulfillment';
  const can = useBusinessAccess();
  const update = useMutation({
    mutationFn: (input: object) => api.post(path, input),
    onMutate: () => report(''),
    onError: error => report(toProblem(error).title),
    onSettled: () => client.invalidateQueries({ queryKey: ['orders'] }),
  });
  const send: Send = (action, body) => update.mutate({ action, revision, requestId: crypto.randomUUID(), ...body });
  const available = garments.flatMap((row, i) => row.cancelled || row.onHold || row.fulfilled ||
    state.attempts.some(a => a.away && a.garments.includes(i)) ? [] : [i]);
  const ready = available.filter(i => garments[i].stage === 'Ready for collection');
  const active = order.status === 'Accepted' && !!available.length;
  const delivery = state.method === 'Delivery';
  if (order.status === 'Declined' || (order.status === 'Cancelled' && !state.attempts.length)) return null;
  return <section className="order-panel">
    <h2>Pickup and delivery</h2>
    <fieldset className="preparation" disabled={update.isPending}>
      {state.attempts.map(row => <section key={row.id} className="preparation">
        <div className="order-heading">
          <strong>{row.status} · {local(row.closedAtUtc || row.atUtc)}</strong>
          {row.address && <span>Fee · {price(row.fee)}</span>}
        </div>
        <p>{row.garments.map(i => garments[i].number).join(', ')}</p>
        {row.address && <p>{row.address}</p>}
        {row.collector && <p>Collected by {row.collector}</p>}
        {row.courier && <p>Courier · {row.courier}</p>}
        {row.phone && <p>Phone · {row.phone}</p>}
        {row.tracking && <p>Tracking · {/^(https?):\/\//i.test(row.tracking)
          ? <a target="_blank" rel="noopener noreferrer" href={row.tracking}>{row.tracking}</a> : row.tracking}</p>}
        {row.expected && <p>Expected · {dateLabel(row.expected)}</p>}
        {row.failure && <p>Delivery failed · {row.failure}</p>}
        {row.away && (!management || can('ConfirmHandover')) && <AttemptActions row={row} send={send} management={management && can('ManageDelivery')} />}
      </section>)}
      {(active || order.status === 'Pending') && <>
        <strong>{delivery ? 'Delivery to ' + state.address : 'Pickup at the shop'}</strong>
        {delivery && (!management || (active && can('ManageDelivery'))) && <Fee details={details} management={management && active} send={send} />}
        {active && (!management || can('ManageDelivery')) && state.delivery && <details>
          <summary>{delivery ? 'Change delivery arrangements' : 'Switch to delivery'}</summary>
          <p>Changes affect the remaining garments. Any fee for the next dispatch will need a new review.</p>
          <form className="preparation" onSubmit={e => {
            e.preventDefault();
            send('Address', { address: new FormData(e.currentTarget).get('address') });
          }}>
            <label>Delivery address<textarea name="address" defaultValue={state.address ?? ''} maxLength={600} required /></label>
            <button>Save delivery address</button>
          </form>
          {delivery && state.pickup && <button onClick={() => {
            if (window.confirm('Switch remaining garments to pickup and remove any unused delivery fee?')) send('Pickup');
          }}>Switch to pickup</button>}
        </details>}
        {management && can('ViewBalances') && can(delivery ? 'ManageDelivery' : 'ConfirmHandover') && active && !!ready.length && (!delivery || state.canDispatch) &&
          <Release ready={ready} details={details} send={send} />}
      </>}
      {update.isPending && <p role="status">Saving…</p>}
    </fieldset>
  </section>;
}

function AttemptActions({ row, send, management }: { row: Attempt; send: Send; management: boolean }) {
  const body = { attemptId: row.id, confirmed: true };
  return <>
    <button onClick={() => {
      if (window.confirm('Confirm all garments in this dispatch reached the customer? This cannot be undone.')) send('Deliver', body);
    }}>Confirm delivery</button>
    {management && <>
      {row.status === 'Dispatched' && <details>
        <summary>Report failed delivery</summary>
        <form className="preparation" onSubmit={e => {
          e.preventDefault();
          send('Fail', { ...body, reason: new FormData(e.currentTarget).get('reason') });
        }}>
          <label>Reason for failed delivery<textarea name="reason" maxLength={500} required /></label>
          <button>Record failure</button>
        </form>
      </details>}
      <p>Confirm return before a new dispatch, pickup or cancellation.</p>
      <button onClick={() => {
        if (window.confirm('Have all these garments been returned to the shop?')) send('Return', body);
      }}>Confirm return to shop</button>
    </>}
  </>;
}

function Fee({ details, management, send }: { details: OrderDetails; management: boolean; send: Send }) {
  const { fulfillment: state, walkIn } = details;
  const [fee, setFee] = useState('');
  const [external, setExternal] = useState(false);
  const paid = Number(fee) > 0;
  const previous = state.attempts.filter(row => row.address);
  const pending = state.approval === 'Awaiting approval';
  const editable = !state.approval || state.approval === 'Declined';
  return <>
    <p>{state.fee == null ? 'Delivery fee pending' : 'Next delivery · ' + price(state.fee) + ' · ' + state.approval}</p>
    {!state.canDispatch && <p>Work can continue. Dispatch waits until the fee is agreed.</p>}
    {!management && pending && <div className="order-heading">
      <button className="solid-action" onClick={() => send('Approve')}>Approve fee</button>
      <button onClick={() => send('Decline')}>Decline fee</button>
    </div>}
    {state.approval === 'Declined' && <p>The tailor can offer a revised fee or free delivery. Cancellation is also available below.</p>}
    {management && <details open={editable}>
      <summary>{editable ? 'Set delivery fee' : 'Revise delivery fee'}</summary>
      <form className="preparation" onSubmit={e => {
        e.preventDefault();
        send('Quote', { fee: Number(fee), external, reviewed: new FormData(e.currentTarget).has('reviewed') });
      }}>
        <label>Delivery fee (₦)
          <input type="number" min="0" max="999999999999.99" step="0.01" inputMode="decimal" required value={fee}
            onChange={e => { setFee(e.target.value); setExternal(false); }} />
        </label>
        <p>Enter 0 for free delivery. This fee applies to the next dispatch only.</p>
        {!!previous.length && paid && <label className="design-check">
          <input key={fee} type="checkbox" name="reviewed" required />
          I reviewed previous fees of {price(previous.reduce((sum, row) => sum + row.fee, 0))} before adding this charge.
        </label>}
        {paid && <label className="design-check">
          <input type="checkbox" required={walkIn} checked={external} onChange={e => setExternal(e.target.checked)} />
          The customer already agreed outside the app{walkIn ? ' (required for walk-ins)' : ''}.
        </label>}
        <button disabled={!fee}>{fee && !paid ? 'Set free delivery' : external ? 'Save agreed fee' : 'Send fee for approval'}</button>
      </form>
    </details>}
  </>;
}

function Release({ details, ready, send }: { details: OrderDetails; ready: number[]; send: Send }) {
  const [thirdParty, setThirdParty] = useState(false);
  const [selected, setSelected] = useState<number[]>([]);
  const dispatch = details.fulfillment.method === 'Delivery';
  const outstanding = details.payments?.order.balance.outstanding;
  return <form className="preparation" onSubmit={e => {
    e.preventDefault();
    const data = new FormData(e.currentTarget);
    send(dispatch ? 'Dispatch' : 'Collect', {
      garments: selected, thirdParty, collector: data.get('collector'), courier: data.get('courier'), phone: data.get('phone'),
      tracking: data.get('tracking'), expected: data.get('expected') || null, confirmed: true, acknowledgedBalance: outstanding,
    });
  }}>
    <strong>{dispatch ? 'Ready to send' : 'Ready for pickup'}</strong>
    {ready.map(i => <label key={i} className="design-check">
      <input type="checkbox" checked={selected.includes(i)}
        onChange={e => setSelected(e.target.checked ? [...selected, i] : selected.filter(x => x !== i))} />
      {dispatch ? 'Send' : 'Collect'} garment {i + 1} · {details.items[details.garments[i].itemIndex].name}
    </label>)}
    {dispatch ? <>
      <label>Courier (optional)<input name="courier" maxLength={120} /></label>
      <label>Tracking reference or link (optional)<input name="tracking" maxLength={500} /></label>
      <label>Expected delivery (optional)<input type="date" min={shopToday()} name="expected" /></label>
    </> : <>
      <label className="design-check">
        <input type="checkbox" checked={thirdParty} onChange={e => setThirdParty(e.target.checked)} />
        Someone else is collecting
      </label>
      {thirdParty && <>
        <p>Check that the customer authorised this person.</p>
        <label>Collector name<input name="collector" required maxLength={160} /></label>
      </>}
    </>}
    {(dispatch || thirdParty) && <label>{dispatch ? 'Courier' : 'Collector'} phone (optional)<input name="phone" type="tel" maxLength={40} /></label>}
    <label className="design-check">
      <input key={selected.join(',') + '/' + thirdParty + '/' + outstanding} type="checkbox" required />
      <span>I confirm {dispatch ? 'dispatch' : 'collection'} of the selected garments{!!outstanding &&
        <strong> with {price(outstanding)} still owed</strong>}.</span>
    </label>
    <button className="studio-primary" disabled={!selected.length}>{dispatch ? 'Dispatch garments' : 'Confirm collection'}</button>
  </form>;
}
