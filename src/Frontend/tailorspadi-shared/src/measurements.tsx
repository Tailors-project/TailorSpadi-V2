import { defaultTimeZone } from './regional';
import { useQuery } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';

export type Unit = 'in' | 'cm';
export interface Version {
  unit: Unit;
  values: Record<string, number>;
  confirmedAtUtc?: string | null;
}
export interface Wearer extends Version {
  id: string;
  name: string;
  wearer?: string | null;
  history?: Version[];
}
export interface Template { name: string; fields: string[]; guide: string | null }
export interface MeasurementSettings {
  unit: Unit;
  fields: string[];
  templates: Template[];
  reviewNeeded: boolean;
  version: number;
}
export const settingsPath = '/backoffice/measurement-settings';
export function useMeasurementSettings(enabled = true) {
  const { api, session } = useAuth();
  return useQuery({
    queryKey: [settingsPath, session?.user.id],
    queryFn: async ({ signal }) => (await api.get<MeasurementSettings>(settingsPath, { signal })).data,
    enabled,
  });
}

export function measurementDue(date?: string | null, now = new Date()) {
  if (!date) return true;
  const anniversary = new Date(date);
  const month = anniversary.getUTCMonth();
  anniversary.setUTCFullYear(anniversary.getUTCFullYear() + 1);
  if (anniversary.getUTCMonth() !== month) anniversary.setUTCDate(0);
  return now >= anniversary;
}

export function convertLength(value: number, from: Unit, to: Unit) {
  return from === to ? value : Number((from === 'cm' ? value / 2.54 : value * 2.54).toFixed(6));
}

export function lengthValue(text: string) {
  const value = text.trim().replace(',', '.');
  if (/^(?:\d+\.?\d*|\.\d+)$/.test(value)) return Number(value);
  const parts = /^(?:(\d+)[ -]+)?(\d+)\s*\/\s*(\d+)$/.exec(value);
  if (!parts || !Number(parts[3]) || Number(parts[2]) >= Number(parts[3])) return NaN;
  return Number(parts[1] ?? 0) + Number(parts[2]) / Number(parts[3]);
}

export function confirmLengths(values: Record<string, number>, unit: Unit) {
  const unusual = Object.entries(values).filter(([, value]) => {
    const inches = convertLength(value, unit, 'in');
    return inches < 1 || inches > 90;
  });
  return !unusual.length || window.confirm('Check these unusual lengths before saving. ' +
    unusual.map(([field, value]) => field + ' ' + value + ' ' + unit).join(', ') + '. Save anyway?');
}

export function LengthInput({ value, unit, change, label, field, required, autoFocus }: {
  field?: string; value: string; unit: Unit; change: (value: string) => void; label: string; required?: boolean; autoFocus?: boolean;
}) {
  return <div className="length-input" role="group" aria-label={field || label}>
    <label>{label}
      <input aria-label={field ? label + ' · ' + field : undefined} value={value} required={required} autoFocus={autoFocus}
        inputMode="text" placeholder={unit === 'in' ? 'e.g. 38 1/8' : 'e.g. 96.5'}
        onChange={event => change(event.target.value)} />
    </label>
    <div>{['¼', '½', '¾'].map((fraction, index) => <button key={fraction} type="button"
      aria-label={'Add ' + fraction + ' ' + unit + ' to ' + (field || label)}
      disabled={!!value && !Number.isFinite(lengthValue(value))}
      onClick={() => change(String((lengthValue(value) || 0) + (index + 1) / 4))}>+{fraction}</button>)}</div>
  </div>;
}

export function History({ versions, unit }: { versions?: Version[]; unit: Unit }) {
  if (!versions?.length) return null;
  return <details><summary>Previous measurements ({versions.length})</summary>
    {versions.map((version, index) => <div key={index}>
      <strong>{version.confirmedAtUtc ? new Date(version.confirmedAtUtc).toLocaleDateString('en-GB', { timeZone: defaultTimeZone }) : 'Earlier record'}</strong>
      {Object.entries(version.values).map(([field, value]) =>
        <p key={field}>{field} · {convertLength(value, version.unit, unit)} {unit}</p>)}
    </div>)}
  </details>;
}

export function fabricLabel(provider?: string) {
  if (provider === 'customer') return 'Sewing only · Customer supplies fabric';
  if (provider === 'tailor') return 'Fabric included';
  return 'Fabric arrangement to be confirmed';
}

export function TemplatePicker({ settings, apply }: {
  settings?: MeasurementSettings; apply: (template: Template) => void;
}) {
  if (!settings?.templates?.length) return null;
  return <label>Apply measurement template
    <select value="" onChange={e => { if (e.target.value) apply(settings.templates[Number(e.target.value)]); }}>
      <option value="">Choose a template</option>
      {settings.templates.map((template, index) => <option value={index} key={template.name}>{template.name}</option>)}
    </select>
  </label>;
}
