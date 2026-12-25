import { convertLength, fabricLabel, type Unit } from './measurements';
import { dateLabel, price } from './Orders';
import type { TenantBranding } from './types';

export type Kind = 'confirmation' | 'sheet' | 'label';
export const titles = { confirmation: 'Order confirmation', sheet: 'Production sheet', label: 'Garment label' };

interface Garment {
  number: string;
  name: string;
  wearer: string;
  due: string;
  cancelled: boolean;
}

interface Confirmation {
  number: string;
  walkIn: boolean;
  customerName: string;
  phone: string;
  submittedAtUtc: string;
  reviewedAtUtc: string;
  items: (Garment & { price: number })[];
  subtotal: number;
  discount: number;
  charges: number;
  deliveryFee?: number;
  total: number;
  cancelled: boolean;
}

interface Sheet extends Garment {
  onHold: boolean;
  provider: string;
  receivedAtUtc?: string;
  options: Record<string, string>;
  instructions: string;
  guide?: string;
  unit: Unit;
  measurements: Record<string, number>;
  required: string[];
  fabric?: { type?: string; colour?: string; quantity?: number; unit?: string };
}

export interface Version {
  version: number;
  paid?: number;
  superseded: boolean;
  atUtc: string;
  actor?: string;
  by: string;
  action: string;
  content: Confirmation | Garment | Sheet;
  fabricPhotos: number[];
}

export interface DocumentRecord {
  kind: Kind;
  photos: number[];
  versions: Version[];
}

export interface Paper {
  kind: Kind;
  title: string;
  business: string;
  number: string;
  version: number;
  superseded: boolean;
  warning: string;
  heading: string;
  subtitle: string;
  rows: string[][];
  photos: string[];
  logo?: string;
  contact?: string;
  walkIn?: boolean;
  total?: string;
  footer?: string;
}

export function paper(record: DocumentRecord, revision: Version, tenant: TenantBranding, images: string[], unit?: Unit): Paper {
  const { kind } = record;
  const { content, version, superseded } = revision;
  const common = { kind, title: titles[kind], business: tenant.name, number: content.number,
    version, superseded, warning: content.cancelled ? 'Cancelled' : '' };
  if ('items' in content) {
    const active = content.items.filter(item => !item.cancelled);
    const rows = content.items.map(item => [
      item.number + ' · ' + item.wearer,
      item.name + (item.cancelled ? ' · Cancelled' : ' · Due ' + dateLabel(item.due)),
      item.cancelled ? '—' : '1 × ' + price(item.price),
    ]);
    rows.push(['Garments · ' + active.length, '', price(content.subtotal)]);
    if (content.discount) rows.push(['Discount', '', '−' + price(content.discount)]);
    if (content.deliveryFee) rows.push(['Delivery', '', price(content.deliveryFee)]);
    if (content.charges) rows.push(['Extra charges', '', price(content.charges)]);
    if (revision.paid != null) {
      rows.push(['Paid', '', price(revision.paid)], ['Outstanding', '', price(Math.max(0, content.total - revision.paid))]);
    }
    return { ...common, walkIn: content.walkIn, logo: tenant.logoUrl ?? undefined,
      contact: [tenant.phone, tenant.email, tenant.address, tenant.city, tenant.state].filter(Boolean).join(' · '),
      heading: [content.customerName, content.phone].filter(Boolean).join(' · '),
      subtitle: 'Ordered ' + dateLabel(content.submittedAtUtc) + ' · Accepted ' + dateLabel(content.reviewedAtUtc),
      rows, photos: [], total: 'Order total · ' + price(content.total),
      footer: 'This confirms the order. It is not proof of payment.' };
  }

  const garment = { ...common, heading: content.wearer, subtitle: content.name + ' · Due ' + dateLabel(content.due) };
  if (!('measurements' in content)) return { ...garment, rows: [], photos: [] };

  const fabric = content.fabric;
  const rows = [
    ['Fabric', [fabricLabel(content.provider), fabric?.type, fabric?.colour,
      fabric?.quantity && [fabric.quantity, fabric.unit].join(' '),
      content.receivedAtUtc && 'Received ' + dateLabel(content.receivedAtUtc)].filter(Boolean).join(' · ')],
    ...Object.entries(content.options),
  ];
  if (content.instructions) rows.push(['Instructions', content.instructions]);
  if (content.guide) rows.push(['Measurement guide', content.guide]);
  const display = unit ?? content.unit;
  const measurements = Object.entries(content.measurements);
  for (const [name, value] of measurements) {
    rows.push([name, convertLength(value, content.unit, display) + ' ' + display]);
  }
  for (const name of content.required) {
    if (!measurements.some(([key]) => key.toLowerCase() === name.toLowerCase())) rows.push([name, 'Pending']);
  }
  return { ...garment, warning: content.onHold ? 'On hold · Do not start work' : common.warning,
    rows, photos: [...record.photos, ...revision.fabricPhotos].map(index => images[index]) };
}
