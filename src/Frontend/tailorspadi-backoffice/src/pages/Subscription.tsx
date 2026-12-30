import { formatMoney } from 'tailorspadi-shared';
import { Billing } from './Billing';
import { useQuery } from '@tanstack/react-query';
import { Link, useLocation, useSearchParams } from 'react-router-dom';
import { featureLabel, ProblemAlert, resourceKeys, resources, toProblem, useAuth, type Plan, type Resource } from 'tailorspadi-shared';

type Summary = {
  owner: boolean; revision: number; current: Plan | null; plans: Plan[]; trialDays: number; trialPlanId: string; resets: string;
  usage: Record<Exclude<Resource, 'storageMb' | 'photos'>, number> & { storageBytes: number };
};
const grid = { display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(min(100%, 14rem), 1fr))', gap: '1rem' };
const format = (value: number) => value.toLocaleString('en-NG', { maximumFractionDigits: 3 });

export function useSubscription(enabled = true) {
  const { api, session } = useAuth();
  return useQuery({ enabled,
    queryKey: ['subscription', session?.tenant?.subdomain, session?.user.id],
    queryFn: async ({ signal }) => (await api.get<Summary>('/backoffice/subscription', { signal })).data,
    refetchInterval: 60000, retry: false, gcTime: 0, staleTime: 0,
  });
}

export function Subscription({ compact = false }: { compact?: boolean }) {
  const { data, error } = useSubscription();
  const [params] = useSearchParams();
  const { state } = useLocation();
  const feature = params.get('feature');
  const matches = data?.plans.filter(plan => feature && plan.features.includes(feature)) ?? [];
  const recommended = matches[0];
  if (error) return <ProblemAlert message={toProblem(error).title} />;
  if (!data) return <p role="status">Loading plan…</p>;
  const { current, usage } = data;
  if (compact && !current) return null;
  const usageGrid = <div style={grid}>{resourceKeys.map(key => {
    const limit = current?.limits[key];
    const used = key === 'storageMb' ? usage.storageBytes / 1048576 : key === 'photos' ? null : usage[key];
    return <div key={key} className="border rounded p-3">
      <strong>{resources[key]}</strong>
      <div>{used === null ? limit ?? 'Unlimited' : format(used) + ' / ' + (limit ?? 'Unlimited')}</div>
      {used !== null && limit != null && limit > 0 && <>
        <progress aria-label={resources[key]} value={Math.min(used, limit)} max={limit}
          style={{ width: '100%', accentColor: used >= limit ? '#b02a37' : used >= limit * .8 ? '#995c00' : '#146349' }} />
        {used >= limit * .8 && <p className="mb-1"><strong>{Math.floor(100 * used / limit)}% used</strong>
          {' '}{data.owner && <Link to="/backoffice/subscription#compare">Upgrade plan</Link>}</p>}
      </>}
      {used !== null && limit != null && <small>{used > limit ? format(used - limit) + ' over limit' : format(limit - used) + ' remaining'}</small>}
    </div>;
  })}</div>;
  return <section className="mb-4" style={{ overflowWrap: 'anywhere' }}>
    {!compact && <h1>Subscription</h1>}
    {!compact && recommended && <>
      <p>Current plan · {current?.name}. {featureLabel(feature!)} is available from <strong>{recommended.name}</strong>.</p>
      <p><a href="#compare">Compare qualifying plans</a> · <Link to={typeof state?.from === 'string' && state.from.startsWith('/backoffice/') ? state.from : '/backoffice'}>Return to previous screen</Link></p>
    </>}
    {current && <Billing feature={recommended ? feature : null} revision={data.revision} compact={compact} plans={data.plans} trialDays={data.trialDays} trialPlanId={data.trialPlanId} />}
    {!compact && <h2>{current ? current.name + ' usage' : 'Before launch'}</h2>}
    {!current && <p>No plan limits apply before launch. You can keep working as usual.</p>}
    {compact ? <details>
      <summary className="py-2">{current?.name} usage · Resets {data.resets}</summary>
      {usageGrid}
    </details> : <>
      {usageGrid}
      <p className="mt-3">Monthly counts reset on {data.resets}. Existing records are kept.</p>
    </>}
    {compact ? <Link to="/backoffice/subscription">Upgrade plan or compare options</Link> : <>
      <h2 id="compare">Compare plans</h2>
      <div style={grid}>{(recommended ? matches : data.plans).map(plan => <article key={plan.id}
        className={'border rounded p-3 ' + (plan.id === recommended?.id ? 'border-success border-3' : '')}>
        {plan.id === recommended?.id && <strong>Minimum qualifying plan</strong>}
        <h3>{plan.name}</h3>
        {plan.id === 'free' ? <p>Free</p> : plan.prices.some(p => p.enabled) ?
          plan.prices.filter(p => p.enabled).map(price => <p key={price.months}>
            {formatMoney(price.amount)} for {price.months} {price.months === 1 ? 'month' : 'months'}
          </p>) : <p>Pricing currently unavailable. {data.owner && <Link to={supportLink(feature || 'Subscription', plan.name)}>Contact Support</Link>}</p>}
        <dl>{resourceKeys.map(key => <div key={key}>
          <dt>{resources[key]}</dt><dd>{plan.limits[key] ?? 'Unlimited'}</dd>
        </div>)}</dl>
        <p>{plan.features.map(featureLabel).join(', ')}</p>
      </article>)}</div>
    </>}
  </section>;
}

export function supportLink(feature: string, plan: string) {
  return '/backoffice/support?subject=' + encodeURIComponent(featureLabel(feature) + ' on ' + plan);
}
