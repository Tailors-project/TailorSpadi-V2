import { strToU8, zipSync } from 'fflate';
import { reportSections, type ReportSummary } from './reportData';

const main = 'http://schemas.openxmlformats.org/spreadsheetml/2006/main';
const relationships = 'http://schemas.openxmlformats.org/officeDocument/2006/relationships';
const packageNamespace = 'http://schemas.openxmlformats.org/package/2006';
const spreadsheet = 'application/vnd.openxmlformats-officedocument.spreadsheetml';

function escapeText(value: string) {
  return value.replace(/[^\u0020-\ud7ff\ue000-\ufffd\u{10000}-\u{10ffff}]/gu, ' ')
    .replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;');
}

// A single worksheet with inline strings (including shop names beginning with "=")
// and numeric measures so Excel can sum or reformat the figures.
export function reportWorkbook(shop: string, report: ReportSummary) {
  const rows: (string | number)[][] = [[shop], ['From', report.from], ['To', report.to]];
  for (const section of reportSections(report)) {
    rows.push([section.title, 'Value']);
    for (const [label, value, money] of section.rows) {
      rows.push([money ? label + ' (NGN)' : label, value]);
    }
    rows.push([section.note], []);
  }
  const cells = rows.map((row, index) => {
    const columns = row.map((value, column) => {
      const ref = (column === 0 ? 'A' : 'B') + (index + 1);
      return typeof value === 'number'
        ? `<c r="${ref}"><v>${value}</v></c>`
        : `<c r="${ref}" t="inlineStr"><is><t>${escapeText(value)}</t></is></c>`;
    });
    return `<row r="${index + 1}">${columns.join('')}</row>`;
  }).join('');
  return zipSync({
    '[Content_Types].xml': strToU8(`<Types xmlns="${packageNamespace}/content-types">
      <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
      <Override PartName="/xl/workbook.xml" ContentType="${spreadsheet}.sheet.main+xml"/>
      <Override PartName="/xl/worksheets/sheet1.xml" ContentType="${spreadsheet}.worksheet+xml"/>
    </Types>`),
    '_rels/.rels': strToU8(`<Relationships xmlns="${packageNamespace}/relationships">
      <Relationship Id="rId1" Type="${relationships}/officeDocument" Target="xl/workbook.xml"/>
    </Relationships>`),
    'xl/workbook.xml': strToU8(`<workbook xmlns="${main}" xmlns:r="${relationships}">
      <sheets><sheet name="Report" sheetId="1" r:id="rId1"/></sheets>
    </workbook>`),
    'xl/_rels/workbook.xml.rels': strToU8(`<Relationships xmlns="${packageNamespace}/relationships">
      <Relationship Id="rId1" Type="${relationships}/worksheet" Target="worksheets/sheet1.xml"/>
    </Relationships>`),
    'xl/worksheets/sheet1.xml': strToU8(`<worksheet xmlns="${main}">
      <cols><col min="1" max="1" width="38" customWidth="1"/><col min="2" max="2" width="24" customWidth="1"/></cols>
      <sheetData>${cells}</sheetData>
    </worksheet>`),
  });
}

export function downloadReportExcel(shop: string, report: ReportSummary, file: string) {
  const blob = new Blob([new Uint8Array(reportWorkbook(shop, report))], { type: spreadsheet + '.sheet' });
  const link = document.createElement('a');
  link.href = URL.createObjectURL(blob);
  link.download = file + '.xlsx';
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 30000);
}
