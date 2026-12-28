export interface ReportSummary {
  from: string;
  to: string;
  orderCount: number;
  orderValue: number | null;
  discounts: number | null;
  deliveryCharges: number | null;
  payments?: { received: number; outstanding: number; customersOwing: number };
}

export interface ReportSection {
  title: string;
  rows: [label: string, value: number, money: boolean][];
  note: string;
}

export function reportSections(report: ReportSummary): ReportSection[] {
  if (report.orderValue == null || report.discounts == null || report.deliveryCharges == null) {
    return [{ title: 'Orders', rows: [['Orders accepted', report.orderCount, false]],
      note: 'Fully cancelled orders are excluded.' }];
  }
  const sections: ReportSection[] = [{
    title: 'Orders',
    rows: [
      ['Orders accepted', report.orderCount, false],
      ['Order value', report.orderValue, true],
      ['Discounts', report.discounts, true],
      ['Delivery charges', report.deliveryCharges, true],
    ],
    note: 'Figures cover orders accepted in this period, including delivery, discounts and cancellations through the end date. Fully cancelled orders are excluded.',
  }];
  if (report.payments) sections.push({
    title: 'Payments',
    rows: [
      ['Payments received', report.payments.received, true],
      ['Outstanding balance', report.payments.outstanding, true],
      ['Customers owing', report.payments.customersOwing, false],
    ],
    note: 'Receipts use the date paid. Closing balances include earlier orders, archived work and paid alterations. External refunds are excluded.',
  });
  return sections;
}
