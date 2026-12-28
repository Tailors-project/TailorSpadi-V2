import { useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { useAccessKey, dateLabel, price, shopToday, toProblem, useAuth, useTenant } from 'tailorspadi-shared';
import { reportSections, type ReportSummary } from 'tailorspadi-shared/src/reportData';

export default function Reports() {
  const { api, session } = useAuth();
  const tenant = useTenant();
  const scope = useAccessKey();
  const [period, setPeriod] = useState('month');
  const [range, setRange] = useState<{ from: string; to: string }>();
  const custom = period === 'custom';
  const params = custom ? { period, ...range } : { period };
  const today = shopToday();
  const query = useQuery({
    queryKey: ['orders', session?.user.id, session?.tenant?.subdomain, 'reports', params, scope],
    queryFn: async ({ signal }) =>
      (await api.get<ReportSummary>('/backoffice/orders/reports', { params, signal })).data,
    enabled: !custom || !!range, staleTime: 0, gcTime: 0,
  });
  const download = useMutation({
    mutationFn: async (format: 'pdf' | 'xlsx') => {
      // Recheck access and payment visibility even if another tab changed settings.
      const { data: report } = await query.refetch({ throwOnError: true });
      if (!report) return;
      const file = 'report-' + report.from + '-' + report.to;
      if (format === 'pdf') {
        await (await import('tailorspadi-shared/src/reportPdf')).downloadReportPdf(tenant.name, report, file);
      } else {
        (await import('tailorspadi-shared/src/reportExcel')).downloadReportExcel(tenant.name, report, file);
      }
    },
  });
  const report = query.isSuccess ? query.data : undefined;
  return <section className="order-page">
    <h1>Reports</h1>
    <form className="d-flex flex-wrap gap-3 align-items-end" onSubmit={event => {
      event.preventDefault();
      const form = new FormData(event.currentTarget);
      setRange({ from: String(form.get('from')), to: String(form.get('to')) });
    }}>
      <label className="d-grid gap-1">Report period
        <select value={period} onChange={event => {
          setPeriod(event.target.value);
          setRange(undefined);
          download.reset();
        }}>
          <option value="today">Today</option>
          <option value="week">This week</option>
          <option value="month">This month</option>
          <option value="year">This year</option>
          <option value="custom">Custom dates</option>
        </select>
      </label>
      {custom && <>
        <label className="d-grid gap-1">From
          <input name="from" type="date" max={today} required defaultValue={today.slice(0, 8) + '01'} onChange={() => setRange(undefined)} />
        </label>
        <label className="d-grid gap-1">To
          <input name="to" type="date" max={today} required defaultValue={today} onChange={() => setRange(undefined)} />
        </label>
        <button className="studio-primary">Show report</button>
      </>}
    </form>
    {query.isFetching && <p role="status">Loading report…</p>}
    {query.isError && <p role="alert">{toProblem(query.error).title} <button onClick={() => void query.refetch()}>Retry</button></p>}
    {report && !query.isError && <>
      <div className="order-heading">
        <strong role="status">{dateLabel(report.from)}{report.from !== report.to && ' – ' + dateLabel(report.to)}</strong>
        <div className="d-flex flex-wrap gap-2">
          <button disabled={download.isPending || query.isFetching} onClick={() => download.mutate('pdf')}>Download PDF</button>
          <button disabled={download.isPending || query.isFetching} onClick={() => download.mutate('xlsx')}>Download Excel</button>
        </div>
      </div>
      {download.isPending && <p role="status">Preparing download…</p>}
      {download.isError && <p role="alert">Couldn’t prepare the report. Try downloading again.</p>}
      {reportSections(report).map(section => <section key={section.title} className="order-panel">
        <h2>{section.title}</h2>
        <dl className="d-grid gap-2">
          {section.rows.map(([label, value, money]) => <div className="order-heading" key={label}>
            <dt className="fw-normal">{label}</dt>
            <dd className="mb-0 fw-bold">{money ? price(value) : value}</dd>
          </div>)}
        </dl>
        <p className="small">{section.note}</p>
      </section>)}
    </>}
  </section>;
}
