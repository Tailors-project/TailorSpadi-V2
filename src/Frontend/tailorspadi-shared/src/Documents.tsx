import { defaultTimeZone } from './regional';
import { useAccessKey } from './businessAccess';
import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { useTenant } from './tenant';
import { useMeasurementSettings } from './measurements';
import { dateLabel, shopToday } from './Orders';
import { paper, titles, type DocumentRecord, type Kind, type Paper } from './documentContent';
import './documents.css';

export default function Documents({ management, path }: { management: boolean; path: string }) {
  const { api, session } = useAuth();
  const scope = useAccessKey();
  const { id } = useParams();
  const [kind, setKind] = useState<Kind>('confirmation');
  const url = path + '/' + id + '/documents/' + kind;
  const query = useQuery({
    queryKey: ['orders', session?.user.id, url, scope],
    queryFn: async ({ signal }) => (await api.get<{ records: DocumentRecord[]; images: string[] }>(url, { signal })).data,
    gcTime: 0,
    staleTime: 0,
    retry: false,
  });

  return <section className="order-page">
    <Link className="page-action page-back" to={path + '/' + id}>
      Back to order
    </Link>
    <h1>{management ? 'Order documents' : 'Order confirmation'}</h1>
    {management && <label className="order-panel d-block">Document type
      <select value={kind} onChange={e => setKind(e.target.value as Kind)}>
        <option value="confirmation">Order confirmation</option>
        <option value="sheet">Production sheets</option>
        <option value="label">Garment labels</option>
      </select>
    </label>}
    {query.isFetching && <p role="status">Loading documents…</p>}
    {query.isError && <p role="alert">Document unavailable. Check your shop and account.
      <button onClick={() => void query.refetch()}>Retry</button>
    </p>}
    {query.data && <Preview key={url} records={query.data.records} images={query.data.images}
      unavailable={query.isFetching || !query.isSuccess} management={management} orderId={id} />}
  </section>;
}

function Preview({ records, images, management, orderId, unavailable }: {
  records: DocumentRecord[]; images: string[]; management: boolean; orderId?: string; unavailable: boolean;
}) {
  const tenant = useTenant();
  const kind = records[0].kind;
  const settings = useMeasurementSettings(kind === 'sheet');
  const [selection, select] = useState(() => records.map((record, i) =>
    record.versions.at(-1)?.content.cancelled && kind !== 'confirmation' ? -1 : i).filter(i => i >= 0));
  const [versions, setVersions] = useState<Record<number, number>>({});
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  const date = dateLabel(shopToday());
  // Keep the selected reprint across background refreshes, even when payment history is hidden.
  if (unavailable) return null;
  const selected = records.map((record, i) => versions[i] == null
    ? record.versions.at(-1)
    : record.versions.find(v => v.version === versions[i]));
  if (selection.some(i => !selected[i])) return <p role="alert">A selected version is no longer available.
    <button onClick={() => setVersions({})}>Show current versions</button>
  </p>;
  const papers = records.flatMap((record, i) => selection.includes(i)
    ? [paper(record, selected[i]!, tenant, images, settings.data?.unit)] : []);
  const current = papers[0];
  async function download() {
    setBusy(true);
    setFailed(false);
    try {
      const { downloadPdf } = await import('./documentPdf');
      await downloadPdf(papers, date);
    } catch {
      setFailed(true);
    } finally {
      setBusy(false);
    }
  }

  if (kind === 'sheet') {
    if (settings.isFetching || settings.isPending) return <p role="status">Loading shop units…</p>;
    if (settings.isError) return <p role="alert">Could not confirm the shop’s measurement unit.
      <button onClick={() => void settings.refetch()}>Retry</button>
    </p>;
  }
  return <>
    {kind !== 'confirmation' && <fieldset className="order-panel">
      <legend>{kind === 'label' ? 'Choose labels' : 'Choose garments'}</legend>
      {records.length > 1 && <button onClick={() => select(selection.length === records.length ? [] : records.map((_, i) => i))}>
        {selection.length === records.length ? 'Clear selection' : 'Select all'}
      </button>}
      {records.map((record, i) => {
        const row = record.versions.at(-1)!.content;
        return <label key={i} className="design-check">
          <input type="checkbox" checked={selection.includes(i)}
            onChange={e => select(e.target.checked ? [...selection, i] : selection.filter(n => n !== i))} />
          {row.number} · {'wearer' in row && row.wearer}{row.cancelled && ' · Cancelled'}
        </label>;
      })}
      <p>Search the garment number in Workshop to see the latest details.</p>
      {kind === 'label' && <small>For a replacement, select only the garment you need to reprint.</small>}
    </fieldset>}
    {records.map((record, i) => record.versions.length > 1 && selection.includes(i) &&
      <details className="order-panel" key={i} open={versions[i] != null}>
        <summary>Version history · {record.versions[0].content.number}</summary>
        {record.versions.map(v => <label className="design-check" key={v.version}>
          <input type="radio" name={'version-' + i} checked={selected[i]?.version === v.version}
            onChange={() => setVersions({ ...versions, [i]: v.version })} />
          <span>V{v.version} · {v.superseded ? 'Superseded' : 'Current'} · {v.action}
            <br /><small>{v.by} · {new Date(v.atUtc).toLocaleString('en-GB', { timeZone: defaultTimeZone })}</small>
            {v.actor && <small className="d-block">Account {v.actor}</small>}
          </span>
        </label>)}
      </details>)}
    {!current ? <p role="status">Select at least one garment to preview.</p> : <>
      <div className="order-heading">
        <button className={management ? 'studio-primary' : 'solid-action'} onClick={() => window.print()}>Print A4</button>
        <button disabled={busy} onClick={() => void download()}>{busy ? 'Preparing PDF…' : 'Download PDF'}</button>
        {kind === 'confirmation' && !current.superseded && !current.warning &&
          <a className="page-action" rel="noopener noreferrer" target="_blank" href={'https://wa.me/?text=' +
            encodeURIComponent([tenant.name, current.title + ' ' + current.number, current.total, current.footer,
              current.walkIn ? '' : window.location.origin + '/customer/orders/' + orderId + '/documents'].join('\n'))}>Share via WhatsApp</a>}
      </div>
      {failed && <p role="alert">PDF unavailable. Choose Print A4 and save as PDF.</p>}
      {kind === 'confirmation' && <p>{!current.walkIn && 'Only the ordering customer can open the shared link. '}To share a copy, download and attach the PDF.</p>}
      <div className="print-pages" data-kind={kind}>
        {papers.map(doc => <Page key={doc.number} doc={doc} date={date} />)}
      </div>
    </>}
  </>;
}

function Page({ doc, date }: { doc: Paper; date: string }) {
  return <article className="print-page" aria-label={titles[doc.kind] + ' ' + doc.number}>
    <header>
      {doc.logo && <img width="52" height="52" src={doc.logo} alt="" />}
      <div>
        <strong>{doc.business}</strong>
        {doc.contact && <p>{doc.contact}</p>}
        <p>{doc.title} · V{doc.version}</p>
        <strong className="print-number">{doc.number}</strong>
      </div>
    </header>
    {doc.superseded && <strong className="print-warning">Superseded</strong>}
    {doc.warning && <strong className="print-warning">{doc.warning}</strong>}
    <h2>{doc.heading}</h2>
    <p>{doc.subtitle}</p>
    {doc.photos.map((src, i) => <img key={i} src={src} alt={'Garment reference ' + (i + 1)} />)}
    {doc.rows.length > 0 && <table aria-label={doc.title + ' details'}>
      <tbody>{doc.rows.map(([name, ...values], i) => <tr key={i}>
        <th scope="row">{name}</th>{values.map((value, n) => <td key={n}>{value}</td>)}
      </tr>)}</tbody>
    </table>}
    {doc.total && <h2>{doc.total}</h2>}
    {doc.footer && <p>{doc.footer}</p>}
    <small>Printed {date} · V{doc.version}{doc.superseded && ' · Superseded'}</small>
  </article>;
}
