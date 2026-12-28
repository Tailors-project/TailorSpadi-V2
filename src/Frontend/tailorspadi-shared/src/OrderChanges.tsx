import { useBusinessAccess } from './businessAccess';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';
import { price, shopToday, dateLabel, type Item, type OrderDetails } from './Orders';

import Fulfillment from './Fulfillment';
import Payments from './Payments';
import Production from './Production';
import Alterations from './Alterations';

export interface Command {
  alterationId?: string;
  photos?: string[];
  action: string;
  garment?: number;
  reason?: string;
  amount?: number;
  date?: string;
  proposal?: string;
  confirmed?: boolean;
}

export default function OrderChanges({ details, management, report, outcomes }: { outcomes: (messages: string[]) => void; details: OrderDetails; management: boolean; report: (message: string) => void }) {
  const { api } = useAuth();
  const client = useQueryClient();
  const navigate = useNavigate();
  const { order, revision, history, garments, walkIn } = details;
  const root = management ? '/backoffice/orders' : '/customer/orders';
  const can = useBusinessAccess();
  const path = root + '/' + order.id;
  const [action, setAction] = useState('');
  const [requestId, setRequestId] = useState(() => crypto.randomUUID());
  const pending = order.status === 'Pending';
  const accepted = order.status === 'Accepted' && details.progress !== 'Fulfilled';
  const held = garments.some(row => row.onHold);
  const change = useMutation({
    mutationFn: async (input: Command) => {
      if (input.action === 'Reschedule') {
        const { data } = await api.get<{ stage: string; previous: string; due: string }[]>(path + '/task-dates', {
          params: { garment: input.garment, date: input.date },
        });
        if (data.length) {
          const changes = data.map(row => row.stage + ' · ' + row.previous + ' → ' + row.due);
          if (!window.confirm(['Change these task deadlines and notify staff?', ...changes].join('\n'))) return false;
          input = { ...input, confirmed: true };
        }
      }
      await api.post(path + '/changes', { ...input, revision, requestId });
      return true;
    },
    onMutate: () => report(''),
    onError: error => report(toProblem(error).title),
    onSuccess: saved => { if (saved) { setAction(''); setRequestId(crypto.randomUUID()); } },
    onSettled: () => client.invalidateQueries({ queryKey: ['orders'] }),
  });
  const [copies, setCopies] = useState<Item[]>([]);
  const repeat = useMutation({
    mutationFn: async () => {
      const cartRevision = management ? undefined : (await api.get<{ revision: number }>('/cart')).data.revision;
      return (await api.post<Item[]>(path + '/repeat', null, { params: { cartRevision } })).data;
    },
    onSuccess: async draft => {
      if (management) {
        navigate(root + '/new' + (details.walkInId ? '?customer=' + details.walkInId : ''), { state: { draft } });
      } else if (!draft[0]?.styleId) {
        if (draft.length > 1) setCopies(draft);
        else navigate(root + '/designs/new', { state: { design: draft[0] } });
      } else {
        await client.invalidateQueries({ queryKey: ['cart'] });
        navigate('/cart');
      }
    },
  });
  const away = new Set(details.fulfillment.attempts.filter(row => row.away).flatMap(row => row.garments));
  const editable = (i: number) => !away.has(i) && !garments[i].cancelled && !garments[i].fulfilled && !garments[i].onHold;
  const atShop = (i: number) => !away.has(i) && !garments[i].cancelled && !garments[i].fulfilled;
  const actions: string[] = [];
  if (pending && (!management || can('CancelOrders'))) actions.push('Cancel');
  if (accepted && management) {
    if (can('EditOrders') && garments.some((_, i) => editable(i))) actions.push('Reschedule', walkIn ? 'Set instructions' : 'Propose instructions');
    if (can('ManageQuotes')) actions.push(walkIn ? 'Add charge' : 'Propose charge');
    if (can('ApplyDiscounts') && !details.discount) actions.push('Discount', 'Percentage discount');
    if (can('CancelOrders') && garments.some((row, i) => row.onHold && atShop(i))) actions.push('Approve cancellation');
    if (can('CancelOrders') && held) actions.push('Decline cancellation');
    if (can('CancelOrders') && garments.some((_, i) => atShop(i))) actions.push('Cancel');
  }
  if (accepted && !management) {
    if (garments.some(row => !row.cancelled && !row.fulfilled && !row.onHold)) actions.push('Request cancellation');
    if (held) actions.push('Withdraw');
  }

  const cancellationDecision = ['Approve cancellation', 'Decline cancellation', 'Withdraw'].includes(action);
  const specific = ['Reschedule', 'Set instructions', 'Propose instructions'].includes(action);
  const money = ['Discount', 'Percentage discount', 'Add charge', 'Propose charge'].includes(action);
  const requiresReturn = specific || action === 'Cancel' || action === 'Approve cancellation';
  const targets = garments.map((row, index) => ({ ...row, index })).filter(row =>
    !row.cancelled && !row.fulfilled && (!requiresReturn || !away.has(row.index)) &&
    (action === 'Cancel' || row.onHold === cancellationDecision));
  const whole = !specific && targets.length === garments.filter(row => !row.cancelled).length;
  const offers = history.filter(event => event.offerId && (event.garment == null || editable(event.garment)));
  return <>
    {details.payments && <Payments report={report} details={details} account={details.payments.order} management={management} />}
    {accepted && management && can('ManageProduction', 'QualityChecks', 'MarkReady', 'ManageFittings') && <Production report={report} outcomes={outcomes} details={details} busy={change.isPending} change={change.mutate} />}
    <Fulfillment details={details} management={management} report={report} />
    {management && can('EditOrders') && (accepted ? !can('ManageProduction', 'QualityChecks', 'MarkReady', 'ManageFittings') :
      details.alterations.some(row => row.active)) &&
      <button disabled={change.isPending} onClick={() => change.mutate({ action: details.urgent ? 'Clear urgency' : 'Mark urgent' })}>
        {details.urgent ? 'Clear urgency' : 'Mark urgent'}
      </button>}
    {garments.some(row => row.fulfilled) && <Alterations report={report} details={details} management={management} busy={change.isPending} change={change.mutate} />}
    {accepted && offers.map(event => <section className="order-panel" key={event.offerId}>
      <h2>{event.garment == null ? 'Extra charge · ' + price(event.amount) : 'New instructions · ' + garments[event.garment].number}</h2>
      <p>{event.reason}</p>
      {management ? <p>Waiting for customer approval</p> : <div className="order-heading">
        {['Approve', 'Decline'].map(decision =>
          <button key={decision} disabled={change.isPending} onClick={() => {
            if (window.confirm(decision + ' this change?')) change.mutate({ action: decision, proposal: event.offerId });
          }}>{decision} change</button>)}
      </div>}
    </section>)}
    {actions.length > 0 && <form className="order-panel" onSubmit={e => {
      e.preventDefault();
      const data = new FormData(e.currentTarget);
      const garment = data.get('garment');
      const confirmation = action === 'Cancel' || action === 'Approve cancellation';
      if (confirmation && !window.confirm('Cancel the selected work? This cannot be undone.')) return;
      change.mutate({ action, garment: garment ? Number(garment) : undefined,
        amount: Number(data.get('amount')), reason: String(data.get('reason') ?? ''),
        date: String(data.get('date') ?? '') || undefined, confirmed: confirmation || data.has('agreed') });
    }}>
      <label>Order actions
        <select value={action} disabled={change.isPending} onChange={e => { setAction(e.target.value); change.reset(); }}>
          <option value="">Choose an action</option>
          {actions.map(value => <option key={value} value={value}>
            {value === 'Cancel' ? 'Cancel order or garment' : value === 'Withdraw' ? 'Withdraw cancellation request' :
              value === 'Discount' ? 'Fixed discount' : value}
          </option>)}
        </select>
      </label>
      {action && <fieldset className="preparation" key={action} disabled={change.isPending}>
        {accepted && !money && <label>Apply to
          <select name="garment" required={!whole} defaultValue="">
            <option value="" disabled={!whole}>{whole ? 'All remaining garments' : 'Select a garment'}</option>
            {targets.map(row => <option key={row.index} value={row.index}>
              {row.number} · {details.items[row.itemIndex].name}
            </option>)}
          </select>
        </label>}
        {money && <label>{action === 'Percentage discount' ? 'Percentage' : 'Amount (₦)'}
          <input name="amount" type="number" min="0.01" step=".01" required
            max={action === 'Percentage discount' ? 100 : action === 'Discount' ? details.subtotal : undefined} />
        </label>}
        {action === 'Reschedule' && <label>New completion date<input type="date" min={shopToday()} name="date" required /></label>}
        {!['Withdraw', 'Approve cancellation', 'Discount', 'Percentage discount'].includes(action) &&
          !(action === 'Cancel' && !management) && <label>
            {action.includes('instructions') ? 'Replacement instructions' : action.includes('charge') ? 'Charge description' : 'Reason'}
            <textarea name="reason" maxLength={1000} required />
          </label>}
        {['Add charge', 'Set instructions'].includes(action) && <label className="design-check">
          <input type="checkbox" name="agreed" required />The customer agreed to this change outside the app.
        </label>}
        {action.startsWith('Propose') && <p>The current agreement stays in place until the customer approves.</p>}
        <button className={management ? 'studio-primary' : 'solid-action'}>{action === 'Cancel' ? 'Confirm cancellation' : action}</button>
      </fieldset>}
    </form>}

    <details className="order-panel">
      <summary>Order history</summary>
      {history.map((event, i) => <div key={i}>
        <strong>{event.status}</strong> · {dateLabel(event.atUtc)} {event.by && ' · ' + event.by}
        {event.garment != null && <span> · {garments[event.garment].number}</span>}
        {event.amount > 0 && <span> · {event.status === 'Percentage discount' ? event.amount + '%' : price(event.amount)}</span>}
        {event.date && <p>{event.previousDate && dateLabel(event.previousDate) + ' → '}{dateLabel(event.date)}</p>}
        {event.reason && <p>{event.reason}</p>}
        {event.previous && <p>Before correction · {event.previous.wearer} · {Object.entries(event.previous.values)
          .map(([name, value]) => name + ' ' + value + ' ' + event.previous!.unit).join(', ')}
          {event.previous.required.length > 0 && ' · Required ' + event.previous.required.join(', ')} {event.previous.guide}</p>}
      </div>)}
    </details>
    {(!management || (can('CreateWalkIns') && can('ViewCustomers'))) && <details className="order-panel">
      <summary>Repeat order</summary>
      <p>{management ? 'Open a private draft. Check the customer, prices and fabric before saving.' :
        details.items[0].styleId ? 'Add the designs to your cart at current prices. Review fabric and choose measurements again.' :
          'Start a new request for a fresh quote.'} Dates, discounts and payments are excluded.</p>
      <button disabled={repeat.isPending} onClick={() => repeat.mutate()}>Create editable copy</button>
      {copies.length > 0 && <p>Choose a version for your new design request.</p>}
      {copies.map((design, index) => <button key={index} onClick={() => navigate(root + '/designs/new', { state: { design } })}>
        {design.quantity} × {design.name} · {design.instructions}
      </button>)}
      {repeat.isError && <p role="alert">{toProblem(repeat.error).title}</p>}
    </details>}
  </>;
}
