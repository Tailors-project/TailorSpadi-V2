export const resources = {
  styles: 'Published styles', photos: 'Photos per style', staff: 'Active staff', learners: 'Active learners',
  customers: 'Customers', orders: 'Orders this month', quotes: 'First quotes this month', storageMb: 'Storage (MB)',
};
export type Resource = keyof typeof resources;
export const resourceKeys = Object.keys(resources) as Resource[];
export type Price = { months: number; amount: number; enabled: boolean };
export type Plan = {
  id: string; name: string; features: string[]; prices: Price[]; custom: boolean;
  limits: Record<Resource, number | null>;
};
export const featureLabel = (name: string) => name.replace(/([a-z])([A-Z])/g, '$1 $2').replace('Overrides', 'Permission overrides');
