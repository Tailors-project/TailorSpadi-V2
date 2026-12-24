import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useQueryClient } from '@tanstack/react-query';
import { toProblem, useAuth, LengthInput, lengthValue, convertLength, confirmLengths, measurementDue, type Wearer } from 'tailorspadi-shared';
import { useShopQuery } from './shopApi';

export type MeasurementProfile = Wearer;
export const measurementPath = '/customer/measurements';
export { convertLength };

interface Entry {
  original?: { value: string; unit: 'cm' | 'in' };
  field: string;
  value: string;
  required: boolean;
}
export function MeasurementEditor({
  profile,
  required = [],
  missingOnly = false,
  onSave,
  onCancel,
}: {
  profile?: MeasurementProfile;
  required?: string[];
  missingOnly?: boolean;
  onSave: (profile: MeasurementProfile) => void | Promise<void>;
  onCancel: () => void;
}) {
  const { api } = useAuth();
  const client = useQueryClient();
  const { register, handleSubmit, formState } = useForm({ defaultValues: { name: profile?.name ?? '', wearer: profile?.wearer ?? '' } });
  const [unit, setUnit] = useState<'cm' | 'in'>(profile?.unit ?? 'in');
  const [entries, setEntries] = useState<Entry[]>(() => {
    const existing = Object.keys(profile?.values ?? {});
    const missing = required.filter(
      (field) => !existing.some((key) => key.toLowerCase() === field.toLowerCase()),
    );
    const names = missingOnly ? missing : [...existing, ...missing];
    return (names.length ? names : ['']).map((field) => ({
      field,
      required: required.some((name) => name.toLowerCase() === field.toLowerCase()),
      value: profile?.values[field]?.toString() ?? '',
    }));
  });
  const [confirmProfile, setConfirmProfile] = useState(false);
  const [error, setError] = useState('');
  function edit(index: number, patch: Partial<Entry>) {
    if (patch.value !== undefined) patch.original = undefined;
    setEntries((previous) => previous.map((entry, i) => (i === index ? { ...entry, ...patch } : entry)));
  }
  function switchUnit(next: 'cm' | 'in') {
    setEntries((previous) =>
      previous.map(entry => {
        const original = entry.original ?? { value: entry.value, unit };
        const length = lengthValue(original.value);
        const value = original.unit === next || !Number.isFinite(length)
          ? original.value : String(convertLength(length, original.unit, next));
        return { ...entry, value, original };
      }),
    );
    setUnit(next);
  }
  const submit = handleSubmit(async ({ name, wearer }) => {
    setError('');
    const storedUnit = profile && entries.every(entry => !entry.value ||
      entry.original?.unit === profile.unit || profile.unit === unit) ? profile.unit : unit;
    const values: Record<string, number> =
      missingOnly && profile
        ? Object.fromEntries(
            Object.entries(profile.values).map(([key, value]) => [
              key,
              convertLength(value, profile.unit, storedUnit),
            ]),
          )
        : {};
    for (const entry of entries) {
      const field = entry.field.trim();
      if (!entry.value.trim() && (!field || entry.required)) continue;
      if (!field || !Number.isFinite(lengthValue(entry.value)) || lengthValue(entry.value) <= 0) {
        setError('Enter a name and a positive length for each measurement.');
        return;
      }
      if (Object.keys(values).some((key) => key.toLowerCase() === field.toLowerCase())) {
        setError('Use each measurement name once.');
        return;
      }
      values[field] = lengthValue(entry.original?.unit === storedUnit ? entry.original.value : entry.value);
    }
    try {
      if (!confirmLengths(values, storedUnit)) return;
      const body = { name: name.trim() || (!wearer.trim() ? 'My measurements' : ''), unit: storedUnit, values, wearer: wearer.trim() || undefined,
        expectedConfirmation: profile?.confirmedAtUtc, expectUndated: profile?.confirmedAtUtc === null || undefined,
        confirm: confirmProfile || undefined };
      const result = profile
        ? await api.put<MeasurementProfile>(measurementPath + '/' + profile.id, body)
        : await api.post<MeasurementProfile>(measurementPath, body);
      await client.invalidateQueries({ queryKey: ['shop'] });
      await client.invalidateQueries({ queryKey: ['cart'] });
      await onSave(result.data);
    } catch (caught) {
      setError(toProblem(caught).title);
    }
  });
  return (
    <form className="sheet-form" onSubmit={submit}>
      <h3>{profile ? 'Edit measurement profile' : 'New measurement profile'}</h3>
      <label>
        Profile name
        <input
          {...register('name')} maxLength={80}
          readOnly={missingOnly}
          autoFocus={!missingOnly}
          placeholder="Optional label, e.g. My shirts"
        />
      </label>
      <label>Wearer’s full name
        <input {...register('wearer')} maxLength={160} placeholder="Leave blank for yourself" />
      </label>
      <label>
        Measurement unit
        <select value={unit} onChange={(e) => switchUnit(e.target.value as 'cm' | 'in')}>
          <option value="cm">Centimetres</option>
          <option value="in">Inches</option>
        </select>
      </label>
      {entries.map((entry, i) => (
        <div className="measure-row" key={i}>
          <label>
            Measurement name
            <input
              required
              readOnly={entry.required}
              value={entry.field}
              onChange={(e) => edit(i, { field: e.target.value })}
            />
          </label>
          <LengthInput field={entry.field || 'measurement ' + (i + 1)} label={'Length (' + unit + ')'} value={entry.value} unit={unit}
            autoFocus={missingOnly && i === 0} change={value => edit(i, { value })} />
          {!entry.required && (
            <button
              type="button"
              aria-label={'Remove measurement ' + (i + 1)}
              onClick={() => setEntries(entries.filter((_, j) => j !== i))}
            >
              Remove
            </button>
          )}
        </div>
      ))}
      {profile && !missingOnly && measurementDue(profile.confirmedAtUtc) && <label>
        <input type="checkbox" checked={confirmProfile} onChange={e => setConfirmProfile(e.target.checked)} />
        I confirm these measurements are up to date
      </label>}
      {!missingOnly && (
        <button
          type="button"
          className="text-action"
          onClick={() => setEntries([...entries, { field: '', value: '', required: false }])}
        >
          Add a measurement
        </button>
      )}
      {error && <p role="alert">{error}</p>}
      <div className="action-row">
        <button type="submit" className="solid-action" disabled={formState.isSubmitting}>
          Save profile
        </button>
        <button type="button" onClick={onCancel}>
          Cancel
        </button>
      </div>
    </form>
  );
}

export function ProfilePicker({
  selected,
  required,
  onSelect,
  deferred,
  busy,
}: {
  selected: string | null;
  required: string[];
  deferred?: boolean;
  onSelect: (id: string | null, defer?: boolean) => Promise<boolean>;
  busy: boolean;
}) {
  const { api } = useAuth();
  const client = useQueryClient();
  const [error, setError] = useState('');
  async function confirm(profile: MeasurementProfile) {
    try {
      await api.put(measurementPath + '/' + profile.id, { name: profile.name, wearer: profile.wearer,
        unit: profile.unit, values: profile.values, confirm: true, expectedConfirmation: profile.confirmedAtUtc });
      await client.invalidateQueries({ queryKey: ['shop'] });
      await client.invalidateQueries({ queryKey: ['cart'] });
    } catch (caught) {
      setError(toProblem(caught).title);
    }
  }
  const profiles = useShopQuery<MeasurementProfile[]>(measurementPath);
  const [editing, setEditing] = useState<MeasurementProfile | 'new' | null>(null);
  const current = profiles.data?.find((p) => p.id === selected);
  const missing = (p: MeasurementProfile) =>
    required.filter(
      (field) => !Object.keys(p.values).some((key) => key.toLowerCase() === field.toLowerCase()),
    );
  if (editing)
    return (
      <MeasurementEditor
        profile={editing === 'new' ? undefined : editing}
        required={required}
        missingOnly={editing !== 'new' && !measurementDue(editing.confirmedAtUtc) && missing(editing).length > 0}
        onCancel={() => setEditing(null)}
        onSave={async (p) => {
          // A failed assignment can be retried without creating a second profile.
          setEditing((await onSelect(p.id)) ? null : p);
        }}
      />
    );
  return (
    <div className="profile-picker">
      {current && deferred && <button disabled={busy} onClick={() => void onSelect(current.id, false)}>Use saved measurements</button>}
      {current && !deferred && measurementDue(current.confirmedAtUtc) && <div>
        {Object.entries(current.values).map(([field, value]) => <p key={field}>{field} · {value} {current.unit}</p>)}
        <p>Are these measurements still correct?</p>
        <button disabled={busy} onClick={() => void confirm(current)}>Confirm measurements</button>
        <button disabled={busy} onClick={() => void onSelect(current.id, true)}>Provide later</button>
      </div>}
      {error && <p role="alert">{error}</p>}
      {profiles.isError && (
        <p role="alert">
          Could not load profiles. <button onClick={() => void profiles.refetch()}>Retry</button>
        </p>
      )}
      <label>
        Measurement profile
        <select
          value={selected ?? ''}
          disabled={busy}
          onChange={async (e) => {
            const picked = profiles.data?.find((p) => p.id === e.target.value);
            if (!e.target.value) await onSelect(null);
            else if (picked && await onSelect(picked.id) && !measurementDue(picked.confirmedAtUtc) && missing(picked).length) setEditing(picked);
          }}
        >
          <option value="">{selected ? 'Remove profile from this garment' : 'Choose a saved profile'}</option>
          {profiles.data?.map((p) => (
            <option value={p.id} key={p.id}>
              {[p.wearer, p.name].filter(Boolean).join(' · ')}
            </option>
          ))}
        </select>
      </label>
      <div className="action-row">
        <button disabled={busy} onClick={() => setEditing('new')}>Create profile</button>
        {current && <button disabled={busy} onClick={() => setEditing(current)}>Edit measurements</button>}
      </div>
    </div>
  );
}
