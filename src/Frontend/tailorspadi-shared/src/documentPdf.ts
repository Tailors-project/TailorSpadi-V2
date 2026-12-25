import pdfMake from 'pdfmake/build/pdfmake';
import fonts from 'pdfmake/build/vfs_fonts';
import type { Column, Content, TDocumentDefinitions } from 'pdfmake/interfaces';
import type { Paper } from './documentContent';

// Convert the shop's WebP assets for the PDF renderer, keeping large photos bounded.
async function jpeg(src: string) {
  const image = new Image();
  image.src = src;
  await image.decode();
  const canvas = document.createElement('canvas');
  const scale = Math.min(1, 720 / Math.max(image.width, image.height));
  canvas.width = Math.max(1, Math.round(image.width * scale));
  canvas.height = Math.max(1, Math.round(image.height * scale));
  const context = canvas.getContext('2d')!;
  context.fillStyle = '#fff';
  context.fillRect(0, 0, canvas.width, canvas.height);
  context.drawImage(image, 0, 0, canvas.width, canvas.height);
  return canvas.toDataURL('image/jpeg', .88);
}

async function section(doc: Paper, date: string): Promise<Content[]> {
  const left: Content[] = [
    { text: doc.business, bold: true, fontSize: 14 },
    doc.contact ?? '',
    doc.title + ' · V' + doc.version,
    { text: doc.number, bold: true, fontSize: 13 },
  ];
  const header: Column[] = [{ stack: left, width: '*' }];
  if (doc.logo) header.unshift({ image: await jpeg(doc.logo), fit: [48, 48], width: 52 });
  const result: Content[] = [{ columns: header, columnGap: 8, marginBottom: 10 }];
  if (doc.superseded) result.push({ text: 'SUPERSEDED', color: '#952f15', bold: true });
  if (doc.warning) result.push({ text: doc.warning, color: '#952f15', bold: true });
  result.push({ text: doc.heading, fontSize: 13, bold: true }, doc.subtitle);
  for (let i = 0; i < doc.photos.length; i += 3) {
    const columns = await Promise.all(doc.photos.slice(i, i + 3).map(async src => ({
      image: await jpeg(src), fit: [145, 118] as [number, number], width: 156,
    })));
    result.push({ columns, marginTop: 8 });
  }
  if (doc.rows.length) result.push({
    table: {
      widths: doc.kind === 'confirmation' ? ['35%', '40%', '25%'] : ['35%', '65%'],
      body: doc.rows.map(row => row.map((value, i) => ({ text: value.replaceAll('₦', 'NGN '), bold: i === 0 }))),
    },
    layout: 'lightHorizontalLines', margin: [0, 12, 0, 12],
  });
  if (doc.total) result.push({ text: doc.total.replaceAll('₦', 'NGN '), bold: true, fontSize: 14 });
  if (doc.footer) result.push(doc.footer);
  result.push({ text: 'Printed ' + date + ' · V' + doc.version + (doc.superseded ? ' · Superseded' : ''), fontSize: 9, marginTop: 8 });
  return result;
}

export async function downloadPdf(papers: Paper[], date: string) {
  const content: Content[] = [];
  if (papers[0].kind === 'label') {
    const body: Content[][] = [];
    for (let i = 0; i < papers.length; i += 2) {
      const next = papers[i + 1];
      body.push([{ stack: await section(papers[i], date), margin: 7 },
        next ? { stack: await section(next, date), margin: 7 } : '']);
    }
    content.push({ table: { widths: ['*', '*'], body, dontBreakRows: true } });
  } else {
    for (const doc of papers) {
      content.push({ stack: await section(doc, date), pageBreak: content.length ? 'before' : undefined });
    }
  }
  const definition: TDocumentDefinitions = {
    pageSize: 'A4', pageMargins: 36, content, defaultStyle: { color: '#173632', fontSize: 10, lineHeight: 1.25 },
  };
  const first = papers[0];
  const name = first.kind + '-' + first.number + (papers.length === 1 ? '-v' + first.version : '-batch');
  await new Promise<void>((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error('PDF timeout')), 60000);
    pdfMake.createPdf(definition, undefined, undefined, fonts as unknown as Record<string, string>)
      .download(name + '.pdf', () => { clearTimeout(timer); resolve(); });
  });
}
