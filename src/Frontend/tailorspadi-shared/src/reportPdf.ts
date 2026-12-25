import pdfMake from 'pdfmake/build/pdfmake';
import fonts from 'pdfmake/build/vfs_fonts';
import type { Content } from 'pdfmake/interfaces';
import { reportSections, type ReportSummary } from './reportData';

export function downloadReportPdf(shop: string, report: ReportSummary, file: string) {
  const content: Content[] = [
    { text: shop, fontSize: 21, bold: true, color: '#215544' },
    { text: 'Business report', fontSize: 15, marginTop: 8 },
    { text: report.from + ' to ' + report.to, marginTop: 4 },
  ];
  for (const section of reportSections(report)) {
    content.push(
      { text: section.title, fontSize: 14, bold: true, margin: [0, 24, 0, 8] },
      {
        table: {
          widths: ['*', 'auto'],
          body: section.rows.map(([label, value, money]) => [label, {
            text: money ? 'NGN ' + value.toLocaleString('en-NG', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) : String(value),
            bold: true, alignment: 'right',
          }]),
        },
        layout: 'lightHorizontalLines',
      },
      { text: section.note, marginTop: 10, fontSize: 10, color: '#455650' },
    );
  }
  return new Promise<void>((resolve, reject) => {
    const timeout = setTimeout(() => reject(new Error('PDF timed out')), 30000);
    pdfMake.createPdf({ content }, undefined, undefined, fonts as unknown as Record<string, string>)
      .download(file + '.pdf', () => { clearTimeout(timeout); resolve(); });
  });
}
