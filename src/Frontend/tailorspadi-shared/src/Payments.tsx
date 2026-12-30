import { defaultTimeZone } from './regional';
import { useBusinessAccess } from './businessAccess';
import { createPortal } from 'react-dom';
import { useEffect, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';
import { price, type OrderDetails } from './Orders';

interface PrintableReceipt {
  business: string; number: string; customer: string; id: string; amount: number;
  receivedAtUtc: string; method: string; alterationId?: string;
}

interface Receipt {
  id: string;
  amount: number;
  method: string;
  note?: string;
  reason?: string;
  corrects?: string;
  receivedAtUtc: string;
  recordedAtUtc: string;
  canCorrect: boolean;
}

interface Account {
  alterationId?: string;
  balance: {
    status: string; total: number; paid: number; outstanding: number;
    excess: number; deposit: number; depositRemaining: number;
  };
  history: Receipt[];
}

export interface PaymentView {
  order: Account;
  alterations: Account[];
}

type Action = 'payment' | 'deposit' | Receipt;

export default function Payments({ details, account, management, report }: {
  report: (message: string) => void;
  details: OrderDetails; account: Account; management: boolean;
}) {
  const { api } = useAuth();
  const client = useQueryClient();
  const { balance, history, alterationId } = account;
  const can = useBusinessAccess();
  const [action, setAction] = useState<Action | null>(null);
  const [receipt, setReceipt] = useState<PrintableReceipt>();
  useEffect(() => {
    if (!receipt) return;
    const close = () => setReceipt(undefined);
    window.addEventListener('afterprint', close);
    window.print();
    return () => window.removeEventListener('afterprint', close);
  }, [receipt]);
  const print = useMutation({
    mutationFn: async (id: string) => (await api.get<PrintableReceipt>(
      '/backoffice/orders/' + details.order.id + '/payments/' + id + '/receipt')).data,
    onSuccess: data => setReceipt(data),
    onError: error => report(toProblem(error).title),
  });
  const [amount, setAmount] = useState('');
  const [requestId, setRequestId] = useState(() => crypto.randomUUID());
  const original = action && typeof action === 'object' ? action : null;
  const deposit = action === 'deposit';
  const maximum = deposit ? balance.total : balance.outstanding + (original?.amount ?? 0);
  const save = useMutation({
    mutationFn: async (data: FormData) => api.post('/backoffice/orders/' + details.order.id + (deposit ? '/deposit' : '/payments'), {
      revision: details.revision, requestId, alterationId, amount: Number(amount), corrects: original?.id,
      reason: data.get('reason'), method: data.get('method'), note: data.get('note'),
    }),
    onMutate: () => report(''),
    onError: error => report(toProblem(error).title),
    onSuccess: () => setAction(null),
    onSettled: () => client.invalidateQueries({ queryKey: ['orders'] }),
  });

  function open(next: Action) {
    report('');
    save.reset();
    setRequestId(crypto.randomUUID());
    setAmount(next === 'payment' ? '' : String(next === 'deposit' ? balance.deposit : next.amount));
    setAction(next);
  }

  return <div className="order-panel" role="region" aria-label={alterationId ? 'Alteration payments' : 'Order payments'}>
    <div className="order-heading">
      <h2>{alterationId ? 'Alteration payments' : 'Payments'}</h2>
      <span className="order-status" data-status={balance.outstanding ? 'Pending' : 'Accepted'}>{balance.status}</span>
    </div>
    <div className="order-heading">
      <span>Received · {price(balance.paid)}</span>
      <strong>Balance · {price(balance.outstanding)}</strong>
    </div>
    {balance.deposit > 0 && <p>Deposit requested · {price(balance.deposit)} · {price(balance.depositRemaining)} left to meet the deposit</p>}
    {balance.excess > 0 && <p role="alert">{price(balance.excess)} received above the revised total. Settle this directly with {management ? 'the customer' : 'your tailor'}.</p>}
    {management && can('RecordPayments') && !action && <div className="order-heading">
      {balance.outstanding > 0 && <button className="studio-primary" onClick={() => open('payment')}>Record payment</button>}
      {can('EditOrders') && !alterationId && details.progress !== 'Fulfilled' && details.order.status === 'Accepted' &&
        <button onClick={() => open('deposit')}>{balance.deposit ? 'Change deposit' : 'Request deposit'}</button>}
    </div>}
    {action && <form key={requestId} onSubmit={e => {
      e.preventDefault();
      if (original && !window.confirm('Correct this entry? The original, reversal and corrected amount will stay in the history.')) return;
      save.mutate(new FormData(e.currentTarget));
    }}>
      <fieldset className="preparation" disabled={save.isPending}>
        <legend>{deposit ? 'Deposit request' : original ? 'Correct payment' : 'Money received'}</legend>
        <p>{deposit ? 'This request does not record money or pause work.' : original ?
          'Only correct entry mistakes. Enter zero for a duplicate. Settle refunds outside the app.' :
          'Enter money you have already received. No money moves through TailorsPadi.'}</p>
        <label>{deposit ? 'Deposit requested (₦)' : original ? 'Correct amount (₦)' : 'Amount received (₦)'}
          <input type="number" inputMode="decimal" required step="0.01" min={original || deposit ? 0 : 0.01} max={maximum}
            placeholder="e.g. 5000" autoFocus value={amount} onChange={e => setAmount(e.target.value)} />
        </label>
        {Number(amount) > maximum && <p role="alert">Enter up to {price(maximum)}.</p>}
        {deposit ? <button type="button" onClick={() => setAmount('0')}>No deposit</button> : <>
          {!original && <button type="button" onClick={() => setAmount(String(maximum))}>Pay full balance</button>}
          {original && <label>Reason for correction (private)<textarea name="reason" maxLength={500} required /></label>}
          <details>
            <summary>More details</summary>
            <label>Payment method (optional)
              <select name="method" defaultValue={original?.method ?? ''}>
                <option value="">Not specified</option>
                <option>Cash</option><option>Transfer</option><option>Card</option><option>Other</option>
              </select>
            </label>
            <label>Private note (optional)<textarea name="note" maxLength={500} defaultValue={original?.note} /></label>
          </details>
        </>}
        <div className="order-heading">
          <button className="studio-primary">{save.isPending ? 'Saving…' : deposit ? 'Save deposit' : original ? 'Save correction' : 'Save payment'}</button>
          <button type="button" onClick={() => { setAction(null); report(''); save.reset(); }}>Cancel</button>
        </div>
      </fieldset>
    </form>}
    {history.length > 0 && <details>
      <summary>Payment history</summary>
      {history.map((row, index) => <div key={row.id}>
        <small className="d-block">Entry {index + 1}{row.corrects && ' · Corrects entry ' + (history.findIndex(entry => entry.id === row.corrects) + 1)}</small>
        <strong>{row.amount < 0 ? 'Reversal' : row.corrects ? 'Correction' : 'Received'} · {price(row.amount)}</strong>
        <p>{new Date(row.recordedAtUtc).toLocaleString('en-GB', { timeZone: defaultTimeZone })}{row.method && ' · ' + row.method}</p>
        {row.corrects && row.amount >= 0 && <p>Originally received {new Date(row.receivedAtUtc).toLocaleDateString('en-GB', { timeZone: defaultTimeZone })}</p>}
        {row.note && <p>Private note · {row.note}</p>}
        {row.reason && row.amount >= 0 && <p>Reason · {row.reason}</p>}
        {management && can('PrintReceipts') && row.amount > 0 && !history.some(entry => entry.corrects === row.id) &&
          <button disabled={print.isPending} onClick={() => print.mutate(row.id)}>Print receipt</button>}
        {management && can('CorrectPayments') && row.canCorrect && !action && <button onClick={() => open(row)}>Correct payment</button>}
      </div>)}
    </details>}
    {receipt && createPortal(<article className="payment-receipt">
      <h1>{receipt.business}</h1>
      <h2>Payment receipt · {receipt.number}</h2>
      <p>{receipt.customer} · {receipt.alterationId ? 'Alteration' : 'Order'}</p>
      <strong>Received {price(receipt.amount)}</strong>
      <p>{new Date(receipt.receivedAtUtc).toLocaleString('en-GB', { timeZone: defaultTimeZone })} {defaultTimeZone} {receipt.method}</p>
      <p>Receipt reference {receipt.id}</p>
    </article>, document.body)}
  </div>;
}
