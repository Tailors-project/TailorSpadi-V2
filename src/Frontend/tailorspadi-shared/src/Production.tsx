import { useBusinessAccess } from './businessAccess';
import { Link } from 'react-router-dom';
import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';
import type { Command } from './OrderChanges';
import { price, type OrderDetails } from './Orders';
import { stages } from './stages';

interface Result { index: number; updated: boolean; message: string }

export default function Production({ details, busy, change, report, outcomes }: {
  report: (message: string) => void; details: OrderDetails; busy: boolean; change: (input: Command) => void; outcomes: (messages: string[]) => void;
}) {
  const { garments, items, revision, urgent, order } = details;
  const can = useBusinessAccess();
  const { api } = useAuth();
  const client = useQueryClient();
  const outstanding = details.payments?.order.balance.outstanding;
  const available = garments.flatMap((row, i) => details.fulfillment.attempts.some(a => a.away && a.garments.includes(i)) || row.cancelled || row.onHold || row.fulfilled ? [] : [i]);
  const [selected, select] = useState(available.length === 1 ? available : []);
  const [providers, setProviders] = useState<Record<number, string>>({});
  const [stage, setStage] = useState('');
  const backwards = stage && selected.some(i => stages.indexOf(garments[i].stage) > stages.indexOf(stage));
  const update = useMutation({
    mutationFn: async (data: FormData) => {
      const targets = selected.map(index => ({ index, provider: providers[index] || undefined, receive: data.has('receive' + index) }));
      return (await api.post<Result[]>('/backoffice/orders/' + order.id + '/stages',
        { revision, targets, stage, reason: data.get('reason'), confirmed: data.has('confirmed'),
          acknowledgedBalance: data.has('confirmed') ? outstanding : undefined })).data;
    },
    onMutate: () => report(''),
    onError: error => report(toProblem(error).title),
    onSuccess: results => outcomes(results.map(row =>
      garments[row.index].number + (row.updated ? ' · Updated · ' : ' · Unchanged · ') + row.message)),
    onSettled: () => client.invalidateQueries({ queryKey: ['orders'] }),
  });

  return <form className="order-panel" onSubmit={e => {
    e.preventDefault();
    update.mutate(new FormData(e.currentTarget));
  }}>
    <div className="order-heading">
      <h2>Production</h2>
      {can('AssignWork') && <Link to={'/backoffice/tasks?all=1&order=' + order.id}>Assign work</Link>}
      {can('EditOrders') && <button type="button" disabled={busy || update.isPending} onClick={() => change({ action: urgent ? 'Clear urgency' : 'Mark urgent' })}>
        {urgent ? 'Clear urgency' : 'Mark urgent'}
      </button>}
    </div>
    {!available.length ? <p>No garments available for production. Check delivery or cancellation details.</p> :
      <fieldset disabled={busy || update.isPending} className="preparation">
        <legend>Choose garments</legend>
        {available.length > 1 && <button type="button" onClick={() => select(selected.length === available.length ? [] : available)}>
          {selected.length === available.length ? 'Clear selection' : 'Select all available'}
        </button>}
        {available.map(i => {
          const garment = garments[i];
          const item = items[garment.itemIndex];
          const current = garment.preparation ?? item;
          const provider = providers[i] || current.fabricProvider;
          const missing = current.requiredMeasurements.some(name =>
            !Object.keys(current.measurements).some(key => key.toLowerCase() === name.toLowerCase()));
          return <div key={i}>
            <label className="design-check">
              <input type="checkbox" checked={selected.includes(i)} onChange={e =>
                select(e.target.checked ? [...selected, i] : selected.filter(index => index !== i))} />
              {garment.number} · {item.name} · {garment.stage}
            </label>
            {selected.includes(i) && (missing ? <small>Complete measurements before starting.</small> : <>
              {current.fabricProvider === 'undecided' && <label>Who supplies fabric for garment {i + 1}?
                <select value={providers[i] ?? ''} onChange={e => setProviders({ ...providers, [i]: e.target.value })}>
                  <option value="">Choose provider</option><option value="customer">Customer</option><option value="tailor">Tailor</option>
                </select>
              </label>}
              {provider === 'customer' && !current.receivedAtUtc && <label className="design-check">
                <input type="checkbox" name={'receive' + i} />Confirm fabric received for garment {i + 1} and start work
              </label>}
            </>)}
          </div>;
        })}
        <label>Production stage
          <select required value={stage} onChange={e => setStage(e.target.value)}>
            <option value="">Choose stage</option>
            {stages.filter(value => {
              if (!can('SkipStages') && selected.some(index => stages.indexOf(value) > stages.indexOf(garments[index].stage) + 1)) return false;
              if (value === 'Collected or delivered') return details.fulfillment.method === 'Pickup' && can('ConfirmHandover') && can('ViewBalances');
              if (value === 'Ready for collection') return can('MarkReady');
              if (value === 'Quality check') return can('QualityChecks');
              if (value === 'Fitting') return can('ManageFittings');
              return can('ManageProduction');
            }).map(value => <option key={value}>{value}</option>)}
          </select>
        </label>
        {backwards && <label>Reason for moving back<textarea required name="reason" maxLength={500} /></label>}
        {stage === 'Collected or delivered' && <label className="design-check">
          <input key={selected.join(',') + '/' + outstanding} type="checkbox" name="confirmed" required />
          <span>{!!outstanding && <strong>Outstanding balance · {price(outstanding)}. </strong>}
            I confirm handover of the selected ready garments to the customer{outstanding ? ' with this balance still owed' : ''}. This cannot be undone.
          </span>
        </label>}
        <button className="studio-primary" disabled={!selected.length}>Update stage ({selected.length})</button>
      </fieldset>}
  </form>;
}
