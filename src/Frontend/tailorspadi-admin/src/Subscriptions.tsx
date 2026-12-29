import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  billingDate, naira, PeriodSummary, ProblemAlert, toProblem, TransferHistory, useAuth,
  type Bank, type BillingInfo, type Transfer,
} from 'tailorspadi-shared';

type Directory = {
  super: boolean; accounts: Bank[]; revision: number; more: boolean;
  shops: { id: string; businessName: string; subdomain: string; pending: boolean }[];
};
type Preview = { previous: string; restored: string; ends?: string; upcoming: string[] };
const path = '/admin/subscriptions';

export function Subscriptions() {
  const { api, session } = useAuth();
  const [selected, select] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(0);
  const directory = useQuery({
    queryKey: ['billing-directory', session?.user.id, search, page], gcTime: 0, retry: false,
    queryFn: async ({ signal }) => (await api.get<Directory>(path, { signal, params: { search, page } })).data,
  });
  if (directory.error) return <ProblemAlert message={toProblem(directory.error).title} />;
  const data = directory.data;
  return <section style={{ overflowWrap: 'anywhere' }}>
    <h1>Subscription payments</h1>
    {data?.super && <BankSettings data={data} refresh={() => directory.refetch()} />}
    <form className="admin-fields my-3" onSubmit={e => {
      e.preventDefault();
      select(''); setSearch(String(new FormData(e.currentTarget).get('search'))); setPage(0);
    }}>
      <label>Business name or shop address<input name="search" className="form-control" /></label>
      <button className="btn btn-outline-primary">Search</button>
    </form>
    {!data ? <p role="status">Loading businesses…</p> : selected ?
      <Review key={selected} id={selected} superAdmin={data.super} back={() => { select(''); void directory.refetch(); }} /> :
      <>
        <p>Businesses awaiting verification appear first.</p>
        {!data.shops.length && <p>No matching businesses.</p>}
        {data.shops.map(shop => <button key={shop.id} className="btn btn-outline-secondary text-start d-block w-100 mb-2"
          onClick={() => select(shop.id)}>{shop.businessName} · {shop.subdomain}{shop.pending && ' · Pending verification'}</button>)}
        <div className="admin-fields">
          <button className="btn btn-link" disabled={!page} onClick={() => setPage(page - 1)}>Previous</button>
          <button className="btn btn-link" disabled={!data.more} onClick={() => setPage(page + 1)}>Next</button>
        </div>
      </>}
  </section>;
}

function BankSettings({ data, refresh }: { data: Directory; refresh: () => Promise<unknown> }) {
  const { api } = useAuth();
  const [id, setId] = useState('');
  const [busy, setBusy] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);
  const bank = data.accounts.find(a => a.id === id);
  return <details className="border rounded p-3 my-3">
    <summary>Bank accounts</summary>
    <p>Only active accounts appear to owners. The first active account becomes primary.</p>
    <label className="w-100">Account to edit<select className="form-select" value={id} onChange={e => {
      setId(e.target.value); setSaved(false); setProblem(null);
    }}>
      <option value="">New bank account</option>
      {data.accounts.map(a => <option key={a.id} value={a.id}>{a.bank} · {a.number} · {a.primary ? 'Primary' : a.active ? 'Active' : 'Inactive'}</option>)}
    </select></label>
    <form key={id + data.revision} onSubmit={async e => {
      e.preventDefault();
      const form = new FormData(e.currentTarget);
      setBusy(true); setSaved(false); setProblem(null);
      try {
        await api.put(path + '/bank', { revision: data.revision, account: {
          id: bank?.id ?? '00000000-0000-0000-0000-000000000000', bank: form.get('bank'), name: form.get('name'),
          number: form.get('number'), active: form.has('active'), primary: form.has('primary'),
        } });
        await refresh(); setSaved(true);
      } catch (error) { setProblem(toProblem(error).title); }
      finally { setBusy(false); }
    }}>
      <label className="d-block my-2">Bank name<input className="form-control" name="bank" defaultValue={bank?.bank} maxLength={100} required /></label>
      <label className="d-block my-2">Account name<input className="form-control" name="name" defaultValue={bank?.name} maxLength={120} required /></label>
      <label className="d-block my-2">Account number<input className="form-control" name="number" inputMode="numeric" pattern="[0-9]+" defaultValue={bank?.number} maxLength={34} required /></label>
      <div className="admin-fields">
        <label><input type="checkbox" name="active" defaultChecked={bank?.active ?? true} /> Active</label>
        <label><input type="checkbox" name="primary" defaultChecked={bank?.primary} /> Primary</label>
        <button disabled={busy} className="btn btn-primary">Save bank account</button>
      </div>
    </form>
    {saved && <p role="status">Bank account saved.</p>}
    <ProblemAlert message={problem} />
  </details>;
}

export function Review({ id, superAdmin, back }: { id: string; superAdmin?: boolean; back: () => void }) {
  const { api, session } = useAuth();
  const [busy, setBusy] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);
  const [message, setMessage] = useState('');
  const [proof, setProof] = useState<{ id: string; url: string }>();
  const [preview, setPreview] = useState<{ id: string; value: Preview; revision: string }>();
  const query = useQuery({
    queryKey: ['subscription-review', session?.user.id, id], gcTime: 0, retry: false,
    queryFn: async ({ signal }) => (await api.get<BillingInfo>(path + '/' + id, { signal })).data,
  });
  const data = query.data;
  async function change(action: string, paymentId?: string, reason?: string, days?: number) {
    if (!data) return;
    setBusy(true); setProblem(null); setMessage(''); setPreview(undefined);
    try {
      const response = await api.post(path + '/' + id, { revision: data.revision, catalogRevision: data.catalogRevision,
        action, paymentId, reason, days });
      await query.refetch();
      if (paymentId && response.data.preview) setPreview({ id: paymentId, value: response.data.preview, revision: response.data.revision });
      setMessage(response.data.message);
    } catch (error) { setProblem(toProblem(error).title); }
    finally { setBusy(false); }
  }
  function controls(p: Transfer) {
    const impact = preview?.id === p.id && preview.revision === data?.revision ? preview.value : null;
    return <>
      {p.hasProof && <button type="button" className="btn btn-link" onClick={async () => {
        try {
          const image = (await api.get(path + '/proof/' + p.id)).data;
          setProof({ id: p.id, url: 'data:' + image.proofType + ';base64,' + image.proof });
        } catch (error) { setProblem(toProblem(error).title); }
      }}>View proof</button>}
      {proof?.id === p.id && <img className="img-fluid d-block" src={proof.url} alt="Submitted transfer proof" />}
      {!p.reviewedAtUtc ? <>
        <p>Verify the reference, receiving account and amount against the bank statement first.</p>
        <button className="btn btn-primary" onClick={() => {
          if (window.confirm('Approve ' + naira(p.amount) + ' for ' + data?.businessName + '?')) void change('approve', p.id);
        }}>Approve payment</button>
        <Reason label="Reject payment" submit={reason => change('reject', p.id, reason)} />
      </> : superAdmin && !p.rejection && !p.reversal && <>
        <button className="btn btn-outline-danger" onClick={() => void change('preview', p.id)}>Preview reversal</button>
        {impact && <div className="my-3">
          <p>Access changes from {impact.previous} to {impact.restored}{impact.ends && ' until ' + billingDate(impact.ends)}.</p>
          <p>Upcoming plans · {impact.upcoming.join(', ') || 'None'}</p>
          <p>This corrects the payment record. Handle any refund separately with the bank.</p>
          <Reason label="Confirm reversal" submit={reason => change('reverse', p.id, reason)} />
        </div>}
      </>}
    </>;
  }
  return <>
    <button className="btn btn-link" onClick={back}>All businesses</button>
    {query.error ? <ProblemAlert message={toProblem(query.error).title} /> : !data ? <p>Loading subscription…</p> :
      !data.active ? <p>Subscriptions have not launched.</p> : <fieldset disabled={busy}>
        <h2>{data.businessName}</h2>
        <PeriodSummary data={data} />
        {data.current?.kind === 'Trial' && <Reason label="Extend trial" days submit={(reason, days) => change('extend', undefined, reason, days)} />}
        <ProblemAlert message={problem} />
        <p role="status">{message}</p>
        <TransferHistory items={data.history} actions={controls} />
      </fieldset>}
  </>;
}

function Reason({ label, days, submit }: { label: string; days?: boolean; submit: (reason: string, days?: number) => Promise<void> }) {
  return <form className="my-2" onSubmit={e => {
    e.preventDefault();
    const form = new FormData(e.currentTarget);
    void submit(String(form.get('reason')), days ? Number(form.get('days')) : undefined);
  }}>
    {days && <label>Additional days<input name="days" className="form-control" type="number" min="1" max="3650" required /></label>}
    <label className="d-block">Reason<input name="reason" className="form-control" maxLength={200} required /></label>
    <button className="btn btn-outline-secondary mt-2">{label}</button>
  </form>;
}
