import { strFromU8, unzipSync } from 'fflate';
import { expect, it } from 'vitest';
import { reportWorkbook } from './reportExcel';
import { reportSections } from './reportData';

const orders = {
  from: '2026-01-01', to: '2026-01-31', orderCount: 1,
  orderValue: 100000, discounts: 5000, deliveryCharges: 500,
};

it('exports numeric amounts and protects user-supplied text', () => {
  const report = { ...orders, payments: { received: 40000.25, outstanding: 59999.75, customersOwing: 1 } };
  const archive = unzipSync(reportWorkbook('=A1 & <shop>', report));
  const xml = strFromU8(archive['xl/worksheets/sheet1.xml']);
  expect(xml).toContain('<t>=A1 &amp; &lt;shop&gt;</t>');
  expect(xml).not.toContain('<f>');
  expect(xml).toContain('<v>40000.25</v>');
  expect(xml).toContain('<v>59999.75</v>');
  expect(xml).toContain('2026-01-31');
});

it('omits all payment fields when tracking is off', () => {
  expect(reportSections(orders).map(section => section.title)).toEqual(['Orders']);
  const archive = unzipSync(reportWorkbook('Shop', orders));
  expect(strFromU8(archive['xl/worksheets/sheet1.xml'])).not.toMatch(/payments|balance|owing/i);
});
