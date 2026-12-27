import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';
import { confirmLengths, convertLength, lengthValue, LengthInput, TemplatePicker, type MeasurementSettings, type Unit } from './measurements';
import type { Item, Preparation } from './Orders';

export interface Fabric {
  type?: string;
  colour?: string;
  quantity?: number | null;
  unit?: string;
  notes?: string;
  photos?: string[];
  remaining?: number | null;
  disposition?: string;
}

export default function GarmentPreparation({ orderId, revision, index, original, current, settings, close, online, started }: {
  started: boolean; online: boolean; orderId: string; revision: number; index: number; original: Item; current: Preparation;
  settings?: MeasurementSettings; close: () => void;
}) {
  const { api } = useAuth();
  const client = useQueryClient();
  const [correct, setCorrect] = useState(false);
  const [correctionReason, setCorrectionReason] = useState('');
  const [wearer, setWearer] = useState(current.wearer);
  const [provider, setProvider] = useState(current.fabricProvider);
  const [receive, setReceive] = useState(false);
  const [guide, setGuide] = useState(current.measurementGuide ?? '');
  const [fabric, setFabric] = useState<Fabric>(current.fabric ?? {});
  const [reading, setReading] = useState(false);
  const [error, setError] = useState('');
  const [unit, setUnit] = useState<Unit>(settings?.unit ?? current.unit ?? 'in');
  const [rows, setRows] = useState(() => {
    const values = Object.entries(current.measurements);
    const fields = [...current.requiredMeasurements];
    for (const [field] of values) {
      if (!fields.some(name => name.toLowerCase() === field.toLowerCase())) fields.push(field);
    }
    return fields.map(name => ({
      name, unit: current.unit ?? unit, required: current.requiredMeasurements.includes(name),
      value: String(values.find(([field]) => field.toLowerCase() === name.toLowerCase())?.[1] ?? ''),
    }));
  });
  const save = useMutation({
    mutationFn: (data: object) => api.put('/backoffice/orders/' + orderId + '/garments/' + index, data),
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['orders'] });
      await client.invalidateQueries({ queryKey: ['/backoffice/measurement-settings'] });
      close();
    },
  });
  function submit() {
    setError('');
    if (started && !correct) {
      save.mutate({ ...current, revision, fabric, receive: false });
      return;
    }
    const measurements: Record<string, number> = Object.create(null);
    const storedUnit = rows.every(row => !row.value || row.unit === current.unit) ? current.unit ?? unit : unit;
    const names = new Set<string>();
    for (const row of rows) {
      const name = row.name.trim();
      if (!name || names.has(name.toLowerCase())) return setError('Give each measurement a distinct name.');
      names.add(name.toLowerCase());
      if (!row.value.trim()) continue;
      const value = lengthValue(row.value);
      if (!(value > 0 && value <= 10000)) return setError('Enter positive lengths up to 10000 or leave blank for later.');
      measurements[name] = convertLength(value, row.unit, storedUnit);
    }
    if (!confirmLengths(measurements, storedUnit)) return;
    if (started && !correctionReason.trim()) return setError('Give a reason for the correction.');
    save.mutate({ revision, wearer, correctionReason, fabricProvider: provider, receive, measurementGuide: guide,
      requiredMeasurements: rows.filter(row => row.required).map(row => row.name), measurements, unit: storedUnit, fabric });
  }

  function photo(file: File) {
    if (file.size > 1_000_000) return setError('Choose a photo up to 1 MB.');
    setError('');
    setReading(true);
    const reader = new FileReader();
    reader.onload = () => setFabric(previous => ({ ...previous, photos: [...(previous.photos ?? []), String(reader.result)] }));
    reader.onerror = () => setError('Could not read the photo. Please try again.');
    reader.onloadend = () => setReading(false);
    reader.readAsDataURL(file);
  }

  return <fieldset className="preparation" disabled={save.isPending}>
    <legend>Garment details</legend>
    {started && <label className="studio-check"><input type="checkbox" checked={correct} onChange={e => setCorrect(e.target.checked)} />Correct locked measurements</label>}
    {started && correct && <label>Correction reason (visible to customer)<textarea maxLength={500} value={correctionReason} onChange={e => setCorrectionReason(e.target.value)} /></label>}
    <label>Wearer’s full name<input disabled={started && !correct} maxLength={160} value={wearer} onChange={e => setWearer(e.target.value)} /></label>
    <label>Fabric provider
      <select value={provider} disabled={started || !!current.receivedAtUtc || original.fabricPrice != null ||
        (online && original.fabricProvider !== 'undecided')}
        onChange={e => { setProvider(e.target.value); setReceive(false); }}>
        <option value="undecided">Decide later</option><option value="customer">Customer</option><option value="tailor">Tailor</option>
      </select>
    </label>
    {provider === 'customer' && !current.receivedAtUtc && <label className="studio-check">
      <input type="checkbox" checked={receive} onChange={e => setReceive(e.target.checked)} /> Record fabric received now
    </label>}
    <details>
      <summary>Add fabric details</summary>
      <div className="studio-fields">
        {(['type', 'colour', 'unit'] as const).map(key => <label key={key}>Fabric {key}
          <input maxLength={key === 'unit' ? 40 : 80} value={fabric[key] ?? ''}
            placeholder={{ type: 'e.g. Linen', colour: 'e.g. Navy', unit: 'e.g. yards' }[key]}
            onChange={e => setFabric({ ...fabric, [key]: e.target.value })} />
        </label>)}
        {(['quantity', 'remaining'] as const).map(key => <label key={key}>Fabric {key}
          <input type="number" min="0" step="any" value={fabric[key] ?? ''}
            onChange={e => setFabric({ ...fabric, [key]: e.target.value ? Number(e.target.value) : null })} />
        </label>)}
        <label>Leftover fabric
          <select value={fabric.disposition ?? 'none'} onChange={e => setFabric({ ...fabric, disposition: e.target.value })}>
            <option value="none">None</option><option value="returned">Returned</option>
            <option value="stored">Stored</option><option value="awaiting collection">Awaiting collection</option>
          </select>
        </label>
      </div>
      <label>Private fabric notes<textarea maxLength={1000} value={fabric.notes ?? ''}
        onChange={e => setFabric({ ...fabric, notes: e.target.value })} /></label>
      <label>Fabric photos (up to three, 1 MB each)
        <input type="file" accept="image/png,image/jpeg,image/webp" disabled={reading || fabric.photos?.length === 3}
          onChange={e => { const file = e.target.files?.[0]; if (file) void photo(file); e.target.value = ''; }} />
      </label>
      {fabric.photos?.map((src, i) => <div key={i}>
        <img width="120" alt={'Fabric sample ' + (i + 1)} src={src} />
        <button type="button" onClick={() => setFabric({ ...fabric, photos: fabric.photos?.filter((_, j) => i !== j) })}>Remove photo {i + 1}</button>
      </div>)}
    </details>
    {(!started || correct) && <>
    <h3>Measurements</h3>
    <p>Changes apply only to this garment. Leave a length blank to provide it later.</p>
    <TemplatePicker settings={settings} apply={template => {
      setGuide(template.guide ?? '');
      const extras = rows.filter(row => row.value && !template.fields.some(field =>
        field.toLowerCase() === row.name.toLowerCase())).map(row => ({ ...row, required: false }));
      setRows(template.fields.map(name => {
        const previous = rows.find(row => row.name.toLowerCase() === name.toLowerCase());
        return { name, unit: previous?.unit ?? unit, value: previous?.value ?? '', required: true };
      }).concat(extras));
    }} />
    <label>Measurement instructions<textarea maxLength={1000} value={guide} onChange={e => setGuide(e.target.value)} /></label>
    <label>Measurement unit<select value={unit} onChange={e => setUnit(e.target.value as Unit)}>
      <option value="in">Inches</option><option value="cm">Centimetres</option>
    </select></label>
    <datalist id={'fields-' + index}>{settings?.fields.map(name => <option key={name}>{name}</option>)}</datalist>
    {rows.map((row, i) => {
      function update(change: Partial<typeof row>) {
        setRows(rows.map((item, j) => i === j ? { ...item, ...change } : item));
      }
      return <div className="studio-fields" key={i}>
        <label>Measurement {i + 1}<input maxLength={80} list={'fields-' + index} value={row.name}
          onChange={e => update({ name: e.target.value })} /></label>
        <LengthInput label={row.name + ' (' + unit + ')'} unit={unit}
          value={row.unit === unit || !Number.isFinite(lengthValue(row.value)) ? row.value : String(convertLength(lengthValue(row.value), row.unit, unit))}
          change={value => update({ value, unit })} />
        <label className="studio-check"><input type="checkbox" checked={row.required}
          onChange={e => update({ required: e.target.checked })} />Required</label>
        <button type="button" onClick={() => setRows(rows.filter((_, j) => i !== j))}>Remove field {i + 1}</button>
      </div>;
    })}
    <button type="button" onClick={() => setRows([...rows, { name: '', value: '', unit, required: true }])}>Add measurement</button>
    </>}
    {(error || save.isError) && <p role="alert">{error || toProblem(save.error).title}</p>}
    <div className="order-heading">
      <button type="button" className="studio-primary" disabled={reading} onClick={submit}>Save garment</button>
      <button type="button" onClick={close}>Cancel</button>
    </div>
  </fieldset>;
}
