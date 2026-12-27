import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useFulfillmentChoice, shopToday, toProblem, useAuth, type OrderSummary } from 'tailorspadi-shared';
import { useCart, type CartLine } from './CartProvider';

export function Checkout({ items, report }: { items: CartLine[]; report: (error: string) => void }) {
  const { session, api } = useAuth();
  const choice = useFulfillmentChoice(false);
  const { cart, busy, refreshing } = useCart();
  const [requestId] = useState(() => crypto.randomUUID());
  const [preferredDate, setPreferredDate] = useState('');
  const client = useQueryClient();
  const navigate = useNavigate();
  const submit = useMutation({
    mutationFn: async () => (await api.post<OrderSummary>('/customer/orders', {
      requestId, ...choice.input, revision: cart.data?.revision, reviewToken: cart.data?.reviewToken, preferredDate: preferredDate || null,
    })).data,
    onSuccess: order => {
      void client.invalidateQueries({ queryKey: ['cart'] });
      void client.invalidateQueries({ queryKey: ['orders'] });
      navigate('/customer/orders/' + order.id, { replace: true });
    },
    onError: error => {
      report(toProblem(error).title);
      if (toProblem(error).code === 'cart_changed') void cart.refetch();
    },
  });

  if (!session) {
    return <Link className="solid-action" to="/customer/login?returnTo=%2Fcart%2Freview">Sign in to place order</Link>;
  }

  return (
    <form onSubmit={e => { e.preventDefault(); report(''); submit.mutate(); }}>
      {choice.fields}
      <label>Preferred completion date (optional)
        <input type="date" value={preferredDate} min={shopToday()} onChange={e => setPreferredDate(e.target.value)} />
      </label>
      {items.some(item => item.missingMeasurements?.length) && <p>You can provide missing measurements later.</p>}
      <p>Your tailor will confirm the dates. No payment is taken here.</p>
      <button className="solid-action" disabled={!choice.ready || busy || refreshing || submit.isPending}>
        {submit.isPending ? 'Placing order...' : 'Place order'}
      </button>
    </form>
  );
}
