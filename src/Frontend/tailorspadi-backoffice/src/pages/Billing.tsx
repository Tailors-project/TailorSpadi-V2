import { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  billingDate, featureLabel, naira, PeriodSummary, ProblemAlert, resourceKeys, resources, toProblem,
  TransferHistory, useAuth, type BillingInfo, type Plan,
} from 'tailorspadi-shared';

type Props = { feature?: string | null; revision: number; compact: boolean; plans: Plan[]; trialDays: number; trialPlanId: string };
const path = '/backoffice/subscription/billing';

export function Billing({ feature, revision, compact, plans, trialDays, trialPlanId }: Props) {
  const { api, session } = useAuth();
  const client = useQueryClient();
  const [problem, setProblem] = useState<string | null>(null);
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);
  const query = useQuery({
    queryKey: ['billing', session?.tenant?.subdomain, session?.user.id], gcTime: 0, retry: false, refetchInterval: 60000,
    queryFn: async ({ signal }) => (await api.get<BillingInfo>(path, { signal })).data,
  });
  const data = query.data;
  if (query.error) return <ProblemAlert message={toProblem(query.error).title} />;
  if (!data) return <p>Loading billing…</p>;
  if (!data.active) return null;
  if (revision !== data.catalogRevision) return <p>Plan details changed. Refresh to review the latest terms.</p>;
  if (compact) return <PeriodSummary data={data} />;
  const name = (id: string) => plans.find(p => p.id === id)?.name;
  const trial = plans.find(p => p.id === trialPlanId && (!feature || p.features.includes(feature)));
  const offers = data.offers.filter(offer => offer.amount > 0 &&
    (!feature || plans.some(p => p.id === offer.planId && p.features.includes(feature))))
    .sort((a, b) => feature ? Number(a.kind === 'Renewal') - Number(b.kind === 'Renewal') : 0);
  async function change(input: object) {
    setBusy(true); setProblem(null); setMessage('');
    try {
      const result = await api.post(path, { revision: data!.revision, catalogRevision: data!.catalogRevision, ...input });
      setMessage(result.data.message);
      await Promise.all([query.refetch(), client.invalidateQueries({ queryKey: ['subscription'] }),
        client.invalidateQueries({ queryKey: ['staff-access'] })]);
    } catch (error) { setProblem(toProblem(error).title); }
    finally { setBusy(false); }
  }
  return <div style={{ overflowWrap: 'anywhere' }}>
    <PeriodSummary data={data} />
    {feature && offers.map(offer => <p key={offer.kind + offer.planId + offer.months}>
      {name(offer.planId)} · {naira(offer.amount)} · {offer.kind === 'Upgrade' ? 'Upgrade for remaining period after approval' : offer.kind + ' for ' + offer.months + ' month(s)'}
    </p>)}
    {data.owner && <fieldset disabled={busy} key={JSON.stringify([data.revision, data.catalogRevision, data.offers, data.accounts])}>
      {data.trialAvailable && trial && <details className="border rounded p-3 mb-3">
        <summary>Review free trial</summary>
        <p>Try {trial.name} for {trialDays} days once. No payment details required. You return to Free unless you upgrade.</p>
        <p>{trial.features.map(featureLabel).join(', ')}</p>
        <button className="btn btn-primary" onClick={() => void change({ action: 'trial' })}>Start Free Trial</button>
      </details>}
      {data.schedule && <p>Changing to {name(data.schedule.planId)} on {billingDate(data.schedule.atUtc)}.
        {!data.pending && <button className="btn btn-link" onClick={() => void change({ action: 'withdraw' })}>Withdraw scheduled change</button>}
      </p>}
      {data.current?.months && !data.upcoming.length && !data.pending && !data.schedule ?
        <Schedule current={data.current.terms} plans={plans.filter(p => p.id === 'free' || data.offers.some(o => o.planId === p.id))} change={change} /> : null}
      {!data.pending && data.schedule?.planId !== 'free' && (offers.length && data.accounts.length ?
        <Transfer key={feature} data={{ ...data, offers }} name={name} change={change} /> : <p>Paid plans are unavailable until pricing and bank details are ready.</p>)}
    </fieldset>}
    <ProblemAlert message={problem} />
    <p role="status">{message}</p>
    <TransferHistory items={data.history} />
  </div>;
}

function Schedule({ current, plans, change }: { current: Plan; plans: Plan[]; change: (input: object) => Promise<void> }) {
  const [id, setId] = useState('free');
  const target = plans.find(p => p.id === id);
  if (!target) return <p>This plan is no longer available. Refresh to review current plans.</p>;
  return <details className="border rounded p-3 mb-3">
    <summary>Change plan at renewal or cancel subscription</summary>
    <label className="w-100">Next plan<select className="form-select" value={id} onChange={e => setId(e.target.value)}>
      {plans.filter(p => p.id !== current.id).map(p => <option key={p.id} value={p.id}>{p.name}</option>)}
    </select></label>
    <p>Keep your benefits until expiry. Existing records are preserved. No refund is issued.</p>
    {id !== 'free' && <p>Submit payment for this plan before renewal. Without approval, Free applies after any eligible grace period.</p>}
    <p>Features lost · {current.features.filter(key => !target.features.includes(key)).map(featureLabel).join(', ') || 'None'}</p>
    <p>Features added · {target.features.filter(key => !current.features.includes(key)).map(featureLabel).join(', ') || 'None'}</p>
    <ul>{resourceKeys.filter(k => current.limits[k] !== target.limits[k]).map(k =>
      <li key={k}>{resources[k]} · {current.limits[k] ?? 'Unlimited'} → {target.limits[k] ?? 'Unlimited'}</li>)}</ul>
    <form onSubmit={e => {
      e.preventDefault();
      void change({ action: 'schedule', planId: id, reason: new FormData(e.currentTarget).get('reason') });
    }}>
      <label className="d-block">Reason (optional)<input name="reason" className="form-control" maxLength={200} /></label>
      <button className="btn btn-outline-secondary mt-2">{id === 'free' ? 'Cancel subscription' : 'Schedule change'}</button>
    </form>
  </details>;
}

function Transfer({ data, name, change }: { data: BillingInfo; name: (id: string) => string | undefined; change: (input: object) => Promise<void> }) {
  const [index, setIndex] = useState(0);
  const [account, setAccount] = useState(0);
  const [copied, setCopied] = useState('');
  const [problem, setProblem] = useState<string | null>(null);
  const bank = data.accounts[account] ?? data.accounts[0];
  const offer = data.offers[index] ?? data.offers[0];
  const details = [bank.bank, bank.name, bank.number].join(' · ');
  return <form className="border rounded p-3" onSubmit={async event => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const file = form.get('proof') as File;
    setProblem(null);
    if (file.size > 2097152) { setProblem('Choose an image up to 2 MB.'); return; }
    let proof: string | undefined;
    if (file.size) {
      try {
        proof = await new Promise<string>((resolve, reject) => {
          const reader = new FileReader();
          reader.onload = () => resolve(String(reader.result).split(',')[1]);
          reader.onerror = reject;
          reader.readAsDataURL(file);
        });
      } catch { setProblem('Could not read the receipt. Choose another file.'); return; }
    }
    await change({ ...offer, action: offer.kind, bankId: bank.id, reference: form.get('reference'), proof });
  }}>
    <h3>Pay by bank transfer</h3>
    {data.paymentInstructions && <p style={{ whiteSpace: 'pre-wrap' }}>{data.paymentInstructions}</p>}
    <label className="d-block">Plan and billing period<select className="form-select" value={index} onChange={e => setIndex(Number(e.target.value))}>
      {data.offers.map((item, i) => <option key={i} value={i}>
        {name(item.planId)} · {item.kind === 'Upgrade' ? 'Upgrade now' : item.kind === 'Renewal' ? 'At renewal' : 'New subscription'} · {item.months} mo · {naira(item.amount)}
      </option>)}
    </select></label>
    <p>{offer.kind === 'Upgrade' ? 'Pay the prorated difference for the remaining days. Your expiry date stays the same.' :
      offer.kind === 'Renewal' ? 'The new period begins when your paid period ends.' : 'Your paid period starts on approval.'}</p>
    <label className="d-block">Receiving bank<select className="form-select" value={account} onChange={e => {
      setAccount(Number(e.target.value)); setCopied('');
    }}>
      {data.accounts.map((item, i) => <option key={item.id} value={i}>{item.bank} · {item.number}{item.primary && ' · Primary'}</option>)}
    </select></label>
    <p className="my-2">{details}</p>
    <button type="button" className="btn btn-outline-secondary" onClick={async () => {
      try { await navigator.clipboard.writeText(details); setCopied('Copied.'); }
      catch { setCopied('Select the bank details above to copy them.'); }
    }}>Copy bank details</button> <span role="status">{copied}</span>
    <p className="mt-3">Transfer <strong>{naira(offer.amount)}</strong> using your banking app. Submit the reference here for manual verification.</p>
    <label className="d-block">Transfer reference<input className="form-control" name="reference" maxLength={120} required /></label>
    <label className="d-block my-3">Proof of payment (optional, up to 2 MB)
      <input type="file" className="form-control" name="proof" accept="image/png,image/jpeg,image/webp" /></label>
    <ProblemAlert message={problem} />
    <button className="btn btn-primary">Submit payment reference</button>
  </form>;
}
