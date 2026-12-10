import { createContext, useContext, useRef, type ReactNode } from 'react';
import { useQuery, useQueryClient, useMutation } from '@tanstack/react-query';
import { useAuth } from 'tailorspadi-shared';

export interface CartLine {
  id: string;
  mergedLineIds?: string[];
  styleId: string;
  styleName: string;
  slug: string;
  quantity: number;
  options: Record<string, string>;
  instructions: string;
  profileId: string | null;
  acceptedPrice: number;
  currentPrice: number | null;
  isAvailable: boolean;
  priceChanged: boolean;
  missingMeasurements: string[];
  requiredMeasurements: string[];
  measurements: Record<string, number>;
  unit: string | null;
}
export interface CartView {
  items: CartLine[];
  quantity: number;
  total: number;
  currency: string;
  revision: number;
}
interface Change {
  method: 'post' | 'put' | 'delete';
  path: string;
  body?: unknown;
}
const headers = { 'X-Requested-With': 'TailorSpadi' };

function useCartState() {
  const { api, session, status } = useAuth();
  const client = useQueryClient();
  const mergedFor = useRef<string | null>(null);
  const key = ['cart', session?.user.id ?? 'guest'];
  const cart = useQuery({
    queryKey: key,
    enabled: status !== 'loading',
    staleTime: 0,
    refetchOnWindowFocus: 'always',
    queryFn: async ({ signal }) => {
      if (session && mergedFor.current !== session.user.id) {
        const response = await api.post<CartView>('/cart/merge', undefined, { headers, signal });
        if (!signal.aborted) mergedFor.current = session.user.id;
        return response.data;
      }
      if (!session) mergedFor.current = null;
      return (await api.get<CartView>('/cart', { signal })).data;
    },
  });
  const mutation = useMutation({
    mutationFn: async ({ method, path, body }: Change) => {
      await client.cancelQueries({ queryKey: key });
      const data = method === 'put' ? { ...(body as object), expectedRevision: cart.data?.revision } : body;
      return (await api.request<CartView>({ method, url: '/cart/items' + path, data, headers })).data;
    },
    onSuccess: (data) => client.setQueryData(key, data),
    onError: () => {
      void client.invalidateQueries({ queryKey: key });
    },
  });
  return { cart, change: mutation.mutateAsync, busy: mutation.isPending || cart.isPending };
}
const Context = createContext<ReturnType<typeof useCartState> | null>(null);
export function CartProvider({ children }: { children: ReactNode }) {
  const state = useCartState();
  return <Context.Provider value={state}>{children}</Context.Provider>;
}
export function useCart() {
  const state = useContext(Context);
  if (!state) throw new Error('CartProvider is required');
  return state;
}
