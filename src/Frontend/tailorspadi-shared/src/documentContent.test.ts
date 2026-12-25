// @vitest-environment jsdom
import { describe, expect, it } from 'vitest';
import { paper, type DocumentRecord, type Version } from './documentContent';
import type { TenantBranding } from './types';

const shop = { name: 'West Studio', phone: '123456789', email: 'shop@example.test' } as TenantBranding;
const garment = { number: 'TP-123-01', wearer: 'Ada Obi', name: 'Linen shirt', due: '2099-06-13', cancelled: false };
const revision: Version = {
  version: 1, superseded: true, by: 'Tailor', action: 'Accepted', atUtc: '2026-12-25T10:00:00Z',
  content: garment, fabricPhotos: [],
};
const label: DocumentRecord = { kind: 'label', photos: [], versions: [revision] };

describe('printable garment content', () => {
  it('keeps contacts, measurements and pricing off replacement labels', () => {
    const result = paper(label, revision, shop, []);
    expect(result.heading).toBe('Ada Obi');
    expect(result.rows).toEqual([]);
    expect(result.contact).toBeUndefined();
    expect(result.total).toBeUndefined();
    expect(result.number).toBe('TP-123-01');
    expect(result.superseded).toBe(true);
  });

  it('converts lengths for the shop, marks missing fields and resolves images without changing the garment number', () => {
    const updated: Version = { ...revision, version: 2, superseded: false, fabricPhotos: [1], content: {
      ...garment, onHold: true, options: {}, provider: 'customer', instructions: 'Short sleeves',
      required: ['Chest', 'Waist'], measurements: { chest: 10 }, unit: 'in',
    } };
    const result = paper({ ...label, kind: 'sheet', photos: [0] }, updated, shop, ['design', 'fabric'], 'cm');
    expect(result.rows).toContainEqual(['chest', '25.4 cm']);
    expect(result.rows).toContainEqual(['Waist', 'Pending']);
    expect(result.warning).toContain('On hold');
    expect(result.photos).toEqual(['design', 'fabric']);
    expect(result.number).toBe(paper(label, revision, shop, []).number);
    expect(result.contact).toBeUndefined();
  });
});
