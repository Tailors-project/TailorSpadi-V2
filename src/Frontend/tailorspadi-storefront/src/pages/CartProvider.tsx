import { createContext, useContext, useRef, useState, type ReactNode } from 'react';
import { useQuery, useQueryClient, useMutation } from '@tanstack/react-query';
import { toProblem, useAuth } from 'tailorspadi-shared';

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
  defer?: boolean;
  wearer?: string | null;
  confirmedAtUtc?: string | null;
  fabricProvider?: string;
  fabricPrice?: number | null;
  measurementGuide?: string | null;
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
  reviewToken: string;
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
  const [blockedUser, setBlockedUser] = useState<string | null>(null);
  const mergedFor = useRef<string | null>(null);
  const owner = session?.user.id ?? 'guest';
  const key = ['cart', owner];
  // Keep drafts through storefront navigation, but never across an identity change.
  const [drafts, setDrafts] = useState<{ owner: string; notes: Record<string, string> }>({ owner, notes: {} });
  if (drafts.owner !== owner) setDrafts({ owner, notes: {} });
  function updateNote(id: string, value?: string) {
    setDrafts(current => {
      if (current.owner !== owner) return current;
      const notes = { ...current.notes };
      if (value === undefined) delete notes[id];
      else notes[id] = value;
      return { owner, notes };
    });
  }
  const cart = useQuery({
    queryKey: key,
    enabled: status !== 'loading',
    staleTime: 0,
    refetchOnWindowFocus: 'always',
    queryFn: async ({ signal }) => {
      if (session && mergedFor.current !== session.user.id) {
        try {
          const response = await api.post<CartView>('/cart/merge', undefined, { headers, signal });
          if (!signal.aborted) {
            mergedFor.current = session.user.id;
            setBlockedUser(null);
          }
          return response.data;
        } catch (error) {
          if (signal.aborted || toProblem(error).code !== 'cart_limit') throw error;
          // A failed merge preserves the guest cookie. Let the shopper make room and retry.
          setBlockedUser(session.user.id);
        }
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
  // Observe refreshes even while checkout is waiting for fulfillment options.
  // An unchanged cart can finish loading without triggering a data update.
  return {
    cart, notes: drafts.notes, updateNote, mergeBlocked: blockedUser === session?.user.id,
    change: mutation.mutateAsync, busy: mutation.isPending || cart.isPending, refreshing: cart.isFetching,
  };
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
