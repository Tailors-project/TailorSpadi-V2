import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useQueryClient } from '@tanstack/react-query';
import { toProblem, useAuth } from 'tailorspadi-shared';
import { useShopQuery } from './shopApi';

export interface MeasurementProfile {
  id: string;
  name: string;
  unit: 'cm' | 'in';
  values: Record<string, number>;
}
export const measurementPath = '/customer/measurements';
export function convertLength(value: number, from: 'cm' | 'in', to: 'cm' | 'in') {
  return from === to ? value : Number((from === 'cm' ? value / 2.54 : value * 2.54).toFixed(6));
}

interface Entry {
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
  const { register, handleSubmit, formState } = useForm({ defaultValues: { name: profile?.name ?? '' } });
  const [unit, setUnit] = useState<'cm' | 'in'>(profile?.unit ?? 'cm');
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
  const [error, setError] = useState('');
  function edit(index: number, patch: Partial<Entry>) {
    setEntries((previous) => previous.map((entry, i) => (i === index ? { ...entry, ...patch } : entry)));
  }
  function switchUnit(next: 'cm' | 'in') {
    setEntries((previous) =>
      previous.map((entry) => ({
        ...entry,
        value: entry.value ? String(convertLength(Number(entry.value), unit, next)) : '',
      })),
    );
    setUnit(next);
  }
  const submit = handleSubmit(async ({ name }) => {
    setError('');
    const values: Record<string, number> =
      missingOnly && profile
        ? Object.fromEntries(
            Object.entries(profile.values).map(([key, value]) => [
              key,
              convertLength(value, profile.unit, unit),
            ]),
          )
        : {};
    for (const entry of entries) {
      const field = entry.field.trim();
      if (!field || !Number.isFinite(Number(entry.value)) || Number(entry.value) <= 0) {
        setError('Enter a name and a positive length for each measurement.');
        return;
      }
      if (Object.keys(values).some((key) => key.toLowerCase() === field.toLowerCase())) {
        setError('Use each measurement name once.');
        return;
      }
      values[field] = Number(entry.value);
    }
    try {
      const body = { name: name.trim(), unit, values };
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
          {...register('name', { required: true })}
          required
          readOnly={missingOnly}
          autoFocus={!missingOnly}
          placeholder="e.g. My measurements"
        />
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
          <label>
            Length ({unit})
            <input
              type="number"
              autoFocus={missingOnly && i === 0}
              min="0.000001"
              step="any"
              required
              value={entry.value}
              onChange={(e) => edit(i, { value: e.target.value })}
            />
          </label>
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
  busy,
}: {
  selected: string | null;
  required: string[];
  onSelect: (id: string | null) => Promise<boolean>;
  busy: boolean;
}) {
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
        missingOnly={editing !== 'new' && missing(editing).length > 0}
        onCancel={() => setEditing(null)}
        onSave={async (p) => {
          // A failed assignment can be retried without creating a second profile.
          setEditing((await onSelect(p.id)) ? null : p);
        }}
      />
    );
  return (
    <div className="profile-picker">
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
            else if (picked && await onSelect(picked.id) && missing(picked).length) setEditing(picked);
          }}
        >
          <option value="">{selected ? 'Remove profile from this garment' : 'Choose a saved profile'}</option>
          {profiles.data?.map((p) => (
            <option value={p.id} key={p.id}>
              {p.name}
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
