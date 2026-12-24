import { useQuery } from '@tanstack/react-query';
import { useAuth, type CatalogCategory, type CatalogPage, type PublicStyle } from 'tailorspadi-shared';

export function useShopQuery<T>(path: string, enabled = true) {
  const { api, session } = useAuth();
  return useQuery({
    queryKey: ['shop', session?.user.id ?? 'guest', path],
    enabled,
    ...(path.startsWith('/catalog/') ? { staleTime: 0 } : {}),
    ...(path.startsWith('/catalog/styles/') ? { gcTime: 0 } : {}),
    queryFn: async ({ signal }) => (await api.get<T>(path, { signal })).data,
  });
}

export type StylePage = CatalogPage<PublicStyle>;
export type Category = CatalogCategory;

export function photoUrl(styleId: string, photoId?: string) {
  return photoId ? '/api/catalog/styles/' + styleId + '/photos/' + photoId : undefined;
}

export function money(value: number | null, currency = 'NGN') {
  return value == null
    ? 'Price unavailable'
    : new Intl.NumberFormat('en-NG', {
        style: 'currency',
        currency,
        maximumFractionDigits: 2,
        minimumFractionDigits: 0,
      }).format(value);
}

export function contactLink(whatsApp: string, phone: string, message = '') {
  const number = whatsApp?.replace(/\D/g, '');
  if (number) return 'https://wa.me/' + number + (message ? '?text=' + encodeURIComponent(message) : '');
  return phone ? 'tel:' + phone.replace(/[^\d+]/g, '') : undefined;
}
