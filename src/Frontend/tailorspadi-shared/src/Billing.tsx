import { defaultTimeZone, formatMoney } from './regional';
import { useState, type ReactNode } from 'react';
import type { Plan } from './plans';

export type Bank = { id: string; bank: string; name: string; number: string; active: boolean; primary: boolean };
export type Transfer = {
  id: string; reference: string; plan: string; amount: number; months: number; kind: string; bank: Bank;
  submittedAtUtc: string; reviewedAtUtc?: string; rejection?: string; hasProof: boolean;
  reversal?: { reason: string; atUtc: string };
};
export type Period = { id: string; kind: string; terms: Plan; start: string; end: string; months: number; price: number };
export type BillingInfo = {
  active: boolean; owner: boolean; businessName: string; revision: string; catalogRevision: number;
  current?: Period; upcoming: Period[]; schedule?: { planId: string; atUtc: string }; graceUntil?: string;
  days: number; pending?: string; trialAvailable: boolean; paymentInstructions?: string; accounts: Bank[]; history: Transfer[];
  offers: { kind: string; planId: string; months: number; amount: number }[];
};

export const billingDate = (value: string) => new Date(value).toLocaleString('en-GB', {
  dateStyle: 'medium', timeStyle: 'short', timeZone: defaultTimeZone,
}) + ' ' + defaultTimeZone;
export const naira = (amount: number) => formatMoney(amount);

export function PeriodSummary({ data }: { data: BillingInfo }) {
  const { current, pending, days, upcoming } = data;
  return <section className="border rounded p-3 mb-3">
    <h3>{current?.terms.name ?? 'Free'} {current?.kind === 'Trial' ? 'trial' : 'plan'}</h3>
    {pending && <p role="status"><strong>Payment verification pending</strong></p>}
    {current && <>
      <p>{billingDate(current.start)} – {billingDate(current.end)}</p>
      {data.graceUntil && days === 0 ? <p>Renewal grace period ends {billingDate(data.graceUntil)}.</p> :
        <p>{days} {days === 1 ? 'day' : 'days'} remaining.
          {days <= 14 && !pending && current.months > 0 && !upcoming.length && !data.schedule && ' Renew to keep your benefits.'}</p>}
    </>}
    {upcoming.map(p => <p key={p.id}>Upcoming {p.terms.name} · {billingDate(p.start)} – {billingDate(p.end)}</p>)}
  </section>;
}

export function TransferHistory({ items, actions }: { items: Transfer[]; actions?: (payment: Transfer) => ReactNode }) {
  const [expanded, setExpanded] = useState(false);
  return <section className="my-4" style={{ overflowWrap: 'anywhere' }}>
    <h3>Subscription payment history</h3>
    {!items.length && <p>No transfers submitted.</p>}
    {items.slice(0, expanded ? items.length : 5).map(item => <article className="border rounded p-3 mb-3" key={item.id}>
      <strong>{item.plan} · {naira(item.amount)}</strong>
      <p>{item.kind} · {item.months} {item.months === 1 ? 'month' : 'months'} · {billingDate(item.submittedAtUtc)}</p>
      <p>Reference {item.reference}</p>
      <p>{item.bank.bank} · {item.bank.name} · {item.bank.number}</p>
      <p>{!item.reviewedAtUtc ? 'Pending verification' : (item.rejection ? 'Rejected' : 'Approved') + ' on ' + billingDate(item.reviewedAtUtc)}</p>
      {item.rejection && <p>{item.rejection}</p>}
      {item.reversal && <p>Reversed on {billingDate(item.reversal.atUtc)} · {item.reversal.reason}</p>}
      {actions?.(item)}
    </article>)}
    {items.length > 5 && <button className="btn btn-link" onClick={() => setExpanded(!expanded)}>{expanded ? 'Show recent transfers' : 'Show all transfers'}</button>}
  </section>;
}
