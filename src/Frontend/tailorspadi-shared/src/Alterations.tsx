import { useBusinessAccess } from './businessAccess';
import { useState } from 'react';
import Payments from './Payments';
import { DesignPhotos } from './DesignPhotos';
import { price, dateLabel, shopToday, type OrderDetails } from './Orders';
import type { Command } from './OrderChanges';

interface Props {
  details: OrderDetails;
  management: boolean;
  busy: boolean;
  change: (input: Command) => void;
  report: (message: string) => void;
}

export default function Alterations(props: Props) {
  const { details, management, busy, change } = props;
  const can = useBusinessAccess();
  return <section className="order-panel">
    <h2>Alterations</h2>
    <p>Each alteration has its own charge. The original order total stays the same.</p>
    {details.alterations.map(row => {
      const account = details.payments?.alterations.find(item => item.alterationId === row.id);
      const decide = (action: string, reason?: string) =>
        change({ action, reason, garment: row.garment, alterationId: row.id });
      return <article key={row.id} className="order-panel">
        <strong>{details.garments[row.garment].number} · {row.status}</strong>
        <p>{row.work}</p>
        <DesignPhotos photos={row.photos} />
        {row.due && <p>Due {dateLabel(row.due)} · {row.charge ? price(row.charge) : 'Free'}</p>}
        {account && <Payments report={props.report} details={details} account={account} management={management} />}
        {row.externalAgreement && <p>Tailor confirmed agreement outside the app.</p>}
        {management && can('EditOrders') && row.status === 'Requested' && <>
          <Offer {...props} request={row} />
          <form onSubmit={e => {
            e.preventDefault();
            decide('Decline alteration', String(new FormData(e.currentTarget).get('reason')));
          }}>
            <label>Reason for declining<textarea required name="reason" maxLength={1000} /></label>
            <button disabled={busy}>Decline alteration</button>
          </form>
        </>}
        {management && can('EditOrders') && row.status === 'In progress' &&
          <button disabled={busy} onClick={() => decide('Complete alteration')}>Complete alteration</button>}
        {!management && row.status === 'Awaiting approval' &&
          <div className="order-heading">{['Approve alteration', 'Decline alteration'].map(action =>
            <button key={action} disabled={busy} onClick={() => {
              if (window.confirm(action + ' for ' + price(row.charge) + '?')) decide(action);
            }}>{action}</button>)}</div>}
      </article>;
    })}
    {(!management || can('EditOrders')) && <details>
      <summary>{management ? 'Add an alteration' : 'Request an alteration'}</summary>
      <Offer {...props} />
    </details>}
  </section>;
}

function Offer({ details, management, busy, change, request }: Props & { request?: OrderDetails['alterations'][number] }) {
  const [photos, setPhotos] = useState<string[]>([]);
  const can = useBusinessAccess();
  const [amount, setAmount] = useState('0');
  const [approval, setApproval] = useState(!details.walkIn);
  const paid = Number(amount) > 0;
  return <form onSubmit={e => {
    e.preventDefault();
    const data = new FormData(e.currentTarget);
    change({ action: management ? 'Accept alteration' : 'Request alteration', garment: request?.garment ?? Number(data.get('garment')),
      alterationId: request?.id, reason: String(data.get('work') ?? ''), amount: Number(amount),
      date: String(data.get('due') ?? '') || undefined, confirmed: data.has('external'), photos });
  }}>
    <fieldset className="preparation" disabled={busy}>
      {!request && <>
        <label>Collected garment<select name="garment" required>
          {details.garments.map((row, index) => row.fulfilled &&
            <option key={index} value={index}>{row.number} · {details.items[row.itemIndex].name}</option>)}
        </select></label>
        <label>Work needed<textarea required name="work" maxLength={1000} placeholder="Shorten both sleeves by 2 cm" /></label>
        {!management && <DesignPhotos photos={photos} change={setPhotos} />}
      </>}
      {management && <>
        <label>Expected completion<input required type="date" name="due" min={shopToday()} /></label>
        <label>Alteration charge (₦, enter 0 for free)
          <input type="number" disabled={!can('ManageQuotes')} required min="0" step=".01" value={amount} onChange={e => {
            setAmount(e.target.value);
            if (!Number(e.target.value)) setApproval(!details.walkIn);
          }} />
        </label>
        {paid && !details.walkIn && <label className="design-check"><input type="checkbox" checked={approval}
          onChange={e => setApproval(e.target.checked)} />Ask the customer to approve before work starts</label>}
        {paid && !approval && <label className="design-check"><input required type="checkbox" name="external" />
          I confirm the customer agreed to this charge outside the app.</label>}
      </>}
      <button className={management ? 'studio-primary' : 'solid-action'}>
        {!management ? 'Send alteration request' : paid && approval ? 'Send for approval' : 'Start alteration'}
      </button>
    </fieldset>
  </form>;
}
