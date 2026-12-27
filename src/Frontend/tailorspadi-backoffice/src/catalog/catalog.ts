import { useQuery } from '@tanstack/react-query';
import {
  toProblem,
  useAuth,
  type CatalogCategory,
  type ManagedStyle,
  type StyleDetails,
} from 'tailorspadi-shared';

export const catalogPath = '/backoffice/catalog';
export const stylesPath = catalogPath + '/styles';

/** The HTTPS gateway shares one host. Vite serves the storefront on its own port. */
export function shopHref(path: string) {
  if (!import.meta.env.DEV || window.location.port !== '5174') return path;
  const destination = new URL(path, window.location.origin);
  destination.port = '5173';
  return destination.href;
}
export const statusNames = {
  draft: 'Draft',
  published: 'Published',
  pending: 'Published with pending edits',
};
export const formatPrice = (value: number | null) =>
  value === null
    ? 'No price'
    : new Intl.NumberFormat('en-NG', { style: 'currency', currency: 'NGN', maximumFractionDigits: 2 }).format(
        value,
      );

export function useCategories() {
  const { api } = useAuth();
  return useQuery({
    queryKey: ['backoffice', 'categories'],
    queryFn: async () => (await api.get<CatalogCategory[]>(catalogPath + '/categories')).data,
  });
}

export function problemText(error: unknown) {
  const problem = toProblem(error);
  return Object.values(problem.errors).flat().join(' ') || problem.title;
}

export function moveItem<T>(items: T[], from: number, to: number): T[] {
  if (to < 0 || to >= items.length) return items;
  const result = [...items];
  result.splice(to, 0, ...result.splice(from, 1));
  return result;
}

/** Compare shopper-visible values. Each color or fabric gets its own line when it changes. */
export function reviewChanges(style: ManagedStyle, categories: CatalogCategory[]) {
  if (!style.live) return [];
  function fields(value: StyleDetails) {
    const result = new Map<string, string>();
    result.set('Style name', value.name);
    result.set('Description', value.description);
    result.set('Category', categories.find((category) => category.id === value.categoryId)?.name ?? 'None');
    result.set('Price', formatPrice(value.price));
    result.set('Previous price', formatPrice(value.previousPrice));
    result.set(
      'Production time',
      value.productionDays === null ? 'Unspecified' : `${value.productionDays} days`,
    );
    result.set('Availability', value.available ? 'Available' : 'Unavailable');
    result.set('Fabric arrangement', value.fabricProvider ?? 'undecided');
    result.set('Fabric portion', String(value.fabricPrice ?? 'Combined'));
    result.set('Measurement instructions', value.measurementGuide ?? '');
    result.set('Required measurements', value.requiredMeasurements.join(', ') || 'None');
    const imageLabel = (id: string | null) => {
      const position = value.photos.findIndex((photo) => photo.id === id);
      return position === -1 ? '' : `Photo ${position + 1}`;
    };
    for (const [index, photo] of value.photos.entries()) {
      result.set(
        'Photo ' + photo.id,
        [`Position ${index + 1}`, photo.alt, `crop ${photo.cropX}%, ${photo.cropY}%`]
          .filter(Boolean)
          .join(' · '),
      );
    }
    result.set('Option groups', value.options.map((group) => group.name).join(', ') || 'None');
    for (const group of value.options) {
      for (const [index, choice] of group.values.entries()) {
        result.set(
          group.name + ' / ' + choice.name,
          [
            choice.available ? 'Available' : 'Unavailable',
            imageLabel(choice.photoId),
            `position ${index + 1}`,
          ]
            .filter(Boolean)
            .join(' · '),
        );
      }
    }
    return result;
  }
  const before = fields(style.live);
  const after = fields(style.draft);
  return [...new Set([...before.keys(), ...after.keys()])]
    .filter((key) => before.get(key) !== after.get(key))
    .map((key) => ({
      field: key.startsWith('Photo ') ? 'Garment photo' : key,
      before: before.get(key) ?? 'None',
      after: after.get(key) ?? 'Removed',
    }));
}
