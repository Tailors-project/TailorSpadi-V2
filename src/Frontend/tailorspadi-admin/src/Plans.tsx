import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { featureLabel, ProblemAlert, resourceKeys, resources, toProblem, useAuth, type Plan, type Price } from 'tailorspadi-shared';

type Catalog = {
  revision: number; plans: Plan[]; features: string[]; trialDays: number; trialPlanId: string; activatedAtUtc: string | null;
};

const path = '/admin/plans';
const grid = { display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(min(100%, 13rem), 1fr))', gap: '1rem' };

export function Plans() {
  const { api, session } = useAuth();
  const client = useQueryClient();
  const queryKey = ['plans', session?.user.id];
  const { data, error } = useQuery({
    queryKey, queryFn: async () => (await api.get<Catalog>(path)).data, refetchOnWindowFocus: false, gcTime: 0,
  });
  const [selected, select] = useState('free');
  const [saving, setSaving] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);
  const [message, setMessage] = useState('');
  if (error) return <ProblemAlert message={toProblem(error).title} />;
  if (!data) return <p role="status">Loading plans…</p>;
  const plan = data.plans.find(item => item.id === selected) ?? { ...data.plans[1], id: '', name: '', prices: [] };
  async function save(change: object) {
    setSaving(true);
    setProblem(null);
    setMessage('');
    try {
      const result = (await api.put<Catalog>(path, { revision: data!.revision, ...change })).data;
      client.setQueryData(queryKey, result);
      if (!selected && 'plan' in change) select(result.plans[result.plans.length - 1].id);
      setMessage('Settings saved.');
    } catch (caught) {
      setProblem(toProblem(caught).title);
    } finally {
      setSaving(false);
    }
  }
  return <section className="mt-4" key={data.revision}>
    <h1>Subscription plans</h1>
    {!data.activatedAtUtc && <p>Subscriptions are inactive. Saving these settings will not start trials or enforce limits.</p>}
    <fieldset disabled={saving}>
      <form className="mb-4" onSubmit={event => {
        event.preventDefault();
        const form = new FormData(event.currentTarget);
        void save({ trialDays: Number(form.get('days')), trialPlanId: form.get('trial') });
      }}>
        <h2>Future trials</h2>
        <div style={grid}>
          <label>Trial plan<select name="trial" className="form-select" defaultValue={data.trialPlanId}>
            {data.plans.filter(p => p.id !== 'free').map(p => <option key={p.id} value={p.id}>{p.name}</option>)}
          </select></label>
          <label>Trial days<input className="form-control" name="days" type="number" min="1" max="3650" required defaultValue={data.trialDays} /></label>
        </div>
        <button className="btn btn-outline-primary mt-2">Save trial settings</button>
      </form>
      <label className="w-100">Choose a plan<select className="form-select" value={selected} onChange={e => {
        select(e.target.value); setProblem(null); setMessage('');
      }}>
        {data.plans.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}
        <option value="">Create a plan</option>
      </select></label>
      <PlanForm key={selected} plan={plan} features={data.features} save={save} />
    </fieldset>
    <ProblemAlert message={problem} />
    <p role="status">{message}</p>
  </section>;
}

function PlanForm({ plan, features, save }: { plan: Plan; features: string[]; save: (change: object) => Promise<void> }) {
  const free = plan.id === 'free';
  const [custom, setCustom] = useState(plan.custom);
  const [periods, setPeriods] = useState([...new Set([1, 3, 6, 12, ...plan.prices.map(p => p.months)])]);
  return <form className="mt-3" onSubmit={event => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const limits = Object.fromEntries(resourceKeys.map(key => [key, form.get(key) === '' ? null : Number(form.get(key))]));
    const prices: Price[] = [];
    if (!free) periods.forEach((_, index) => {
      const amount = Number(form.get('amount' + index));
      if (amount) prices.push({ months: Number(form.get('months' + index)), amount, enabled: form.has('enabled' + index) });
    });
    void save({ plan: { ...plan, name: form.get('name'), custom, limits, features: form.getAll('features'), prices },
      applyIncreases: form.has('apply') });
  }}>
    <label className="w-100">Plan name<input className="form-control" required maxLength={60} name="name" defaultValue={plan.name} /></label>
    <h2 className="mt-4">Allowances</h2>
    <p>Leave a field blank for unlimited usage. Enter 0 to prevent additions.</p>
    <div style={grid}>{resourceKeys.map(key => <label key={key}>{resources[key]}
      <input className="form-control" name={key} type="number" min="0" placeholder="Unlimited" defaultValue={plan.limits[key] ?? ''} />
    </label>)}</div>
    <h2 className="mt-4">Features</h2>
    <div style={grid}>{features.map(key => <label key={key}>
      <input type="checkbox" name="features" value={key} defaultChecked={plan.features.includes(key)}
        disabled={free && ['Staff', 'Learners'].includes(key)} /> {featureLabel(key)}
    </label>)}</div>
    {!free && <>
      <h2 className="mt-4">Billing periods</h2>
      {!plan.id && <label><input type="checkbox" checked={custom} onChange={e => setCustom(e.target.checked)} /> Custom periods</label>}
      <p>Enter the total price for each period in naira. A blank price removes that period.</p>
      {periods.map((months, index) => {
        const price = plan.prices.find(p => p.months === months);
        return <div style={grid} className="mb-3 border-bottom pb-2" key={index}>
          <label>Months<input className="form-control" type="number" min="1" required readOnly={!custom}
            defaultValue={months} name={'months' + index} /></label>
          <label>Price (NGN)<input className="form-control" name={'amount' + index} type="number" min="0.01" step="0.01"
            defaultValue={price?.amount} /></label>
          <label><input type="checkbox" name={'enabled' + index} defaultChecked={price?.enabled ?? false}
            onChange={event => {
              const field = event.target.form?.elements.namedItem('amount' + index) as HTMLInputElement;
              field.required = event.target.checked;
            }} /> Enabled</label>
        </div>;
      })}
      {custom && <button className="btn btn-outline-secondary" type="button"
        onClick={() => setPeriods([...periods, Math.max(...periods) + 1])}>Add billing period</button>}
      {plan.id && <label className="d-block my-3"><input type="checkbox" name="apply" /> Apply higher allowances to current subscribers now</label>}
    </>}
    <p className="mt-3">{free ? 'Changes apply immediately once subscriptions are active.' : 'Purchased terms stay in place until renewal.'}</p>
    <button className="btn btn-primary">Save plan</button>
  </form>;
}
