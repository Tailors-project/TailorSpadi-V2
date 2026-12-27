import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';

interface Methods { pickup: boolean; delivery: boolean; version: number }
interface Address { id: string; label: string; line1: string; city: string; state: string; country: string }
const business = '/backoffice/orders/fulfillment';

function useMethods(management: boolean, enabled = true) {
  const { session, api } = useAuth();
  const path = management ? business : '/customer/orders/fulfillment';
  return useQuery({
    queryKey: ['fulfillment', session?.user.id, path],
    queryFn: async ({ signal }) => (await api.get<Methods>(path, { signal })).data,
    enabled: enabled && !!session, staleTime: 0,
  });
}

export function FulfillmentSettings() {
  const query = useMethods(true);
  const { api } = useAuth();
  const client = useQueryClient();
  const save = useMutation({
    mutationFn: (method: string) => api.put(business, {
      pickup: method !== 'delivery', delivery: method !== 'pickup', version: query.data?.version,
    }),
    onSettled: () => client.invalidateQueries({ queryKey: ['fulfillment'] }),
  });
  const methods = query.data;
  return <details className="order-panel">
    <summary>Pickup and delivery settings</summary>
    <p>Changes apply to new orders. You arrange deliveries and set fees after checking each address.</p>
    {query.isPending && <p role="status">Loading options…</p>}
    {query.isError && <p role="alert">{toProblem(query.error).title} <button onClick={() => void query.refetch()}>Retry</button></p>}
    {methods && <form key={methods.version} className="preparation" onSubmit={e => {
      e.preventDefault();
      save.mutate(String(new FormData(e.currentTarget).get('methods')));
    }}>
      <label>Available methods
        <select name="methods" defaultValue={methods.delivery ? methods.pickup ? 'both' : 'delivery' : 'pickup'}
          onChange={() => save.reset()} disabled={save.isPending}>
          <option value="pickup">Pickup only</option>
          <option value="delivery">Delivery only</option>
          <option value="both">Pickup and delivery</option>
        </select>
      </label>
      <button disabled={save.isPending}>Save methods</button>
    </form>}
    {save.isSuccess && <p role="status">Methods saved for new orders.</p>}
    {save.isError && <p role="alert">{toProblem(save.error).title}</p>}
  </details>;
}

export function useFulfillmentChoice(management: boolean, enabled = true) {
  const query = useMethods(management, enabled);
  const { api, session } = useAuth();
  const [delivery, setDelivery] = useState(false);
  const [address, setAddress] = useState('');
  const deliver = !!query.data?.delivery && (delivery || !query.data.pickup);
  const saved = useQuery({
    queryKey: ['fulfillment', session?.user.id, 'addresses'],
    queryFn: async ({ signal }) => (await api.get<Address[]>('/customer/addresses', { signal })).data,
    enabled: deliver && !management && enabled, staleTime: 0, gcTime: 0,
  });
  const fields = <div className="preparation">
    {query.isPending && <p role="status">Loading pickup and delivery options…</p>}
    {query.isError && <p role="alert">{toProblem(query.error).title} <button type="button" onClick={() => void query.refetch()}>Retry</button></p>}
    {query.data && (query.data.delivery && query.data.pickup ? <label>Receive garments by
      <select value={deliver ? 'Delivery' : 'Pickup'} onChange={e => setDelivery(e.target.value === 'Delivery')}>
        <option>Pickup</option><option>Delivery</option>
      </select>
    </label> : <strong>{deliver ? 'Delivery only' : 'Pickup at the shop'}</strong>)}
    {deliver && <>
      {!!saved.data?.length && <label>Use a saved address
        <select value="" onChange={e => setAddress(e.target.value)}>
          <option value="">Choose an address or type below</option>
          {saved.data.map(row => <option value={[row.line1, row.city, row.state, row.country].filter(Boolean).join(', ')} key={row.id}>
            {row.label} · {row.line1}
          </option>)}
        </select>
      </label>}
      <label>Delivery address
        <textarea required maxLength={600} placeholder="Street, city, state and country" value={address} onChange={e => setAddress(e.target.value)} />
      </label>
      <p>Delivery fee pending. The tailor will review this address before adding a fee.</p>
    </>}
  </div>;
  return {
    fields, ready: query.isSuccess && (!deliver || !!address.trim()),
    input: deliver ? { method: 'Delivery', address } : { method: 'Pickup' },
    reset: () => { setAddress(''); setDelivery(false); },
  };
}
