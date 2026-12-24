import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { settingsPath, toProblem, useAuth, useMeasurementSettings, type MeasurementSettings, type Unit } from 'tailorspadi-shared';
import { useUnsavedChanges } from '../catalog/useUnsavedChanges';

export default function MeasurementSettingsPage() {
  const query = useMeasurementSettings();
  if (query.isError) return <p role="alert">{toProblem(query.error).title} <button onClick={() => void query.refetch()}>Retry</button></p>;
  if (!query.data) return <p role="status">Loading measurements...</p>;
  return <SettingsForm initial={query.data} />;
}

function SettingsForm({ initial }: { initial: MeasurementSettings }) {
  const { api, session } = useAuth();
  const client = useQueryClient();
  const [saved, setSaved] = useState(initial);
  const [unit, setUnit] = useState(initial.unit);
  const [rows, setRows] = useState(() => initial.templates.map(t => ({
    key: crypto.randomUUID(), name: t.name, fields: t.fields.join(', '), guide: t.guide ?? '',
  })));
  const [dirty, setDirty] = useState(false);
  useUnsavedChanges(dirty);
  const save = useMutation({
    mutationFn: async () => (await api.put<MeasurementSettings>(settingsPath, {
      unit, version: saved.version, templates: rows.map(row => ({
        name: row.name, guide: row.guide, fields: row.fields.split(',').map(field => field.trim()).filter(Boolean),
      })),
    })).data,
    onSuccess: data => {
      client.setQueryData([settingsPath, session?.user.id], data);
      setSaved(data);
      setDirty(false);
    },
  });
  return <form className="order-page" onSubmit={event => { event.preventDefault(); save.mutate(); }}>
    <h1>Measurements</h1>
    <fieldset disabled={save.isPending}>
      <section className="order-panel">
        <label>Preferred unit
          <select value={unit} onChange={event => { setUnit(event.target.value as Unit); setDirty(true); }}>
            <option value="in">Inches</option><option value="cm">Centimetres</option>
          </select>
        </label>
        <p>Saved measurements keep their original units. Templates are private to this shop.</p>
        {saved.reviewNeeded && <p>Check whether existing prices include fabric. Open each style in
          {' '}<Link to="/backoffice/styles">your catalog</Link> and publish its fabric arrangement.</p>}
      </section>
      <h2>Measurement templates</h2>
      {rows.map((row, index) => {
        function update(change: Partial<typeof row>) {
          setRows(rows.map(item => item.key === row.key ? { ...item, ...change } : item));
          setDirty(true);
        }
        return <section className="order-panel" key={row.key}>
          <label>Template name
            <input autoFocus={!row.name && index === rows.length - 1} required maxLength={80} value={row.name}
              placeholder="e.g. Kaftan" onChange={e => update({ name: e.target.value })} />
          </label>
          <label>Measurements, separated by commas
            <textarea required value={row.fields} placeholder="Chest, Sleeve length, Top length"
              onChange={e => update({ fields: e.target.value })} />
          </label>
          <label>Instructions (optional)
            <textarea maxLength={1000} value={row.guide} placeholder="e.g. Keep the tape level."
              onChange={e => update({ guide: e.target.value })} />
          </label>
          <button type="button" onClick={() => {
            if (row.name && !window.confirm('Delete this template when you save? Existing garments will stay unchanged.')) return;
            setRows(rows.filter(item => item.key !== row.key));
            setDirty(true);
          }}>Delete template</button>
        </section>;
      })}
      <div className="order-heading">
        <button type="button" disabled={rows.length >= 100} onClick={() => {
          setRows([...rows, { key: crypto.randomUUID(), name: '', fields: '', guide: '' }]);
          setDirty(true);
        }}>Add template</button>
        <button className="studio-primary">{save.isPending ? 'Saving...' : 'Save settings'}</button>
      </div>
      {save.isSuccess && !dirty && <p role="status">Settings saved.</p>}
      {save.isError && <p role="alert">{toProblem(save.error).title}</p>}
    </fieldset>
  </form>;
}
