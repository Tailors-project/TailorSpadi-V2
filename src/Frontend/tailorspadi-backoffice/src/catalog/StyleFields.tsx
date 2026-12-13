import { useState } from 'react';
import {
  useAuth,
  type CatalogCategory,
  type StyleDetails,
  type StyleOption,
  type StylePhoto,
} from 'tailorspadi-shared';
import { moveItem, problemText, stylesPath } from './catalog';
import { ProtectedPhoto } from './ProtectedPhoto';

interface FieldsProps {
  value: StyleDetails;
  edit: (update: (current: StyleDetails) => StyleDetails) => void;
}

export function GarmentFields({ value, edit, categories }: FieldsProps & { categories: CatalogCategory[] }) {
  function change<K extends keyof StyleDetails>(key: K, next: StyleDetails[K]) {
    edit((current) => ({ ...current, [key]: next }));
  }
  const optionalNumber = (input: string) => (input.trim() === '' ? null : Number(input));
  return (
    <section className="studio-panel">
      <h2>Garment details</h2>
      <label>
        Style name
        <input value={value.name} onChange={(event) => change('name', event.target.value)} />
      </label>
      <label>
        Description
        <textarea
          rows={3}
          value={value.description}
          onChange={(event) => change('description', event.target.value)}
        />
      </label>
      <div className="studio-fields">
        <label>
          Category
          <select
            value={value.categoryId ?? ''}
            onChange={(event) => change('categoryId', event.target.value || null)}
          >
            <option value="">Uncategorized</option>
            {[true, false].map(platform => {
              const items = categories.filter(item => Boolean(item.platform) === platform && (item.active || item.id === value.categoryId));
              return items.length > 0 && <optgroup key={String(platform)} label={platform ? 'Platform categories' : 'Shop categories'}>
                {items.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
              </optgroup>;
            })}
          </select>
        </label>
        <label>
          Production time (days)
          <input
            type="number"
            min="0"
            step="1"
            value={value.productionDays ?? ''}
            onChange={(event) => change('productionDays', optionalNumber(event.target.value))}
          />
        </label>
        <label>
          Price (₦)
          <input
            type="number"
            min="0"
            step=".01"
            value={value.price ?? ''}
            onChange={(event) => change('price', optionalNumber(event.target.value))}
          />
        </label>
        <label>
          Previous price (₦)
          <input
            type="number"
            min="0"
            step=".01"
            value={value.previousPrice ?? ''}
            onChange={(event) => change('previousPrice', optionalNumber(event.target.value))}
          />
        </label>
      </div>
      <label className="studio-check">
        <input
          type="checkbox"
          checked={value.available}
          onChange={(event) => change('available', event.target.checked)}
        />{' '}
        Available to order
      </label>
    </section>
  );
}

export function PhotoFields({
  value,
  edit,
  styleId,
  onUploading,
}: FieldsProps & { styleId: string; onUploading: (active: boolean) => void }) {
  const { api } = useAuth();
  const [remaining, setRemaining] = useState<File[]>([]);
  const [error, setError] = useState('');
  const [progress, setProgress] = useState('');
  async function upload(files: File[]) {
    setError('');
    setRemaining([]);
    if (!files.length) return;
    if (files.length > 12 - value.photos.length) {
      setError(`Choose up to ${12 - value.photos.length} more photos for this style.`);
      return;
    }
    const invalid = files.find(file => !['image/png', 'image/jpeg', 'image/webp'].includes(file.type));
    if (invalid) {
      setError(`${invalid.name}: choose a PNG, JPEG or WebP image.`);
      return;
    }
    onUploading(true);
    let index = 0;
    try {
      for (; index < files.length; index++) {
        setProgress(`Uploading photo ${index + 1} of ${files.length}...`);
        const body = new FormData();
        body.append('file', files[index]);
        const { data } = await api.post<{ id: string }>(`${stylesPath}/${styleId}/photos`, body);
        edit((current) => ({
          ...current,
          photos: [...current.photos, { id: data.id, alt: '', cropX: 50, cropY: 50 }],
        }));
      }
    } catch (caught) {
      setError(`${files[index].name}: ${problemText(caught)}`);
      setRemaining(files.slice(index));
    } finally {
      setProgress('');
      onUploading(false);
    }
  }
  function updatePhoto(id: string, patch: Partial<StylePhoto>) {
    edit((current) => ({
      ...current,
      photos: current.photos.map((photo) => (photo.id === id ? { ...photo, ...patch } : photo)),
    }));
  }
  function remove(id: string) {
    edit((current) => ({
      ...current,
      photos: current.photos.filter((photo) => photo.id !== id),
      options: current.options.map((group) => ({
        ...group,
        values: group.values.map((choice) => (choice.photoId === id ? { ...choice, photoId: null } : choice)),
      })),
    }));
  }
  return (
    <section className="studio-panel">
      <h2>Photos</h2>
      <p className="studio-hint">Choose up to 12 photos. The first is the cover.</p>
      <ol className="studio-media">
        {value.photos.map((photo, index) => (
          <li key={photo.id}>
            <div className="studio-media-frame">
              <ProtectedPhoto styleId={styleId} name={value.name} photo={photo} />
            </div>
            <div>
              <label>
                Photo {index + 1} description
                <input value={photo.alt} onChange={(e) => updatePhoto(photo.id, { alt: e.target.value })} />
              </label>
              <div className="studio-actions">
                <button
                  disabled={index === 0}
                  onClick={() =>
                    edit((current) => ({ ...current, photos: moveItem(current.photos, index, index - 1) }))
                  }
                  aria-label={`Move photo ${index + 1} earlier`}
                >
                  Earlier
                </button>
                <button
                  disabled={index === value.photos.length - 1}
                  onClick={() =>
                    edit((current) => ({ ...current, photos: moveItem(current.photos, index, index + 1) }))
                  }
                  aria-label={`Move photo ${index + 1} later`}
                >
                  Later
                </button>
                <button onClick={() => remove(photo.id)} aria-label={`Remove photo ${index + 1}`}>
                  Remove
                </button>
              </div>
              {index === 0 && (
                <details className="studio-disclosure">
                  <summary>Adjust catalog crop</summary>
                  <label>
                    Horizontal focus
                    <input
                      type="range"
                      min="0"
                      max="100"
                      value={photo.cropX}
                      onChange={(e) => updatePhoto(photo.id, { cropX: Number(e.target.value) })}
                    />
                  </label>
                  <label>
                    Vertical focus
                    <input
                      type="range"
                      min="0"
                      max="100"
                      value={photo.cropY}
                      onChange={(e) => updatePhoto(photo.id, { cropY: Number(e.target.value) })}
                    />
                  </label>
                </details>
              )}
            </div>
          </li>
        ))}
      </ol>
      {value.photos.length < 12 && (
        <label>
          Upload photos
          <input
            type="file"
            accept="image/png,image/jpeg,image/webp"
            multiple
            disabled={Boolean(progress)}
            onChange={(e) => {
              const files = Array.from(e.target.files ?? []);
              e.target.value = '';
              void upload(files);
            }}
          />
        </label>
      )}
      {progress && <p role="status">{progress}</p>}
      {error && (
        <p role="alert">
          {error} {remaining.length > 0 && <button onClick={() => void upload(remaining)}>Retry remaining photos</button>}
        </p>
      )}
    </section>
  );
}

export function OptionsFields({ value, edit }: FieldsProps) {
  function nextLabel(prefix: string, existing: { name: string }[]) {
    const names = new Set(existing.map((item) => item.name.trim().toLowerCase()));
    let number = 1;
    while (names.has((prefix + ' ' + number).toLowerCase())) number++;
    return prefix + ' ' + number;
  }
  function setGroups(update: (groups: StyleOption[]) => StyleOption[]) {
    edit((current) => ({ ...current, options: update(current.options) }));
  }
  function updateGroup(index: number, update: (group: StyleOption) => StyleOption) {
    setGroups((groups) => groups.map((group, position) => (position === index ? update(group) : group)));
  }
  return (
    <section className="studio-panel">
      <h2>Style options</h2>
      <p className="studio-hint">Offer colors, fabrics, sizes or custom choices.</p>
      {value.options.map((group, index) => (
        <fieldset key={index} className="studio-option-group">
          <legend>{group.name || 'New option group'}</legend>
          <label>
            Group name
            <input
              value={group.name}
              placeholder="Color"
              onChange={(e) => {
                const name = e.target.value;
                updateGroup(index, (item) => ({ ...item, name }));
              }}
            />
          </label>
          {group.values.map((choice, position) => {
            function setChoice(patch: Partial<typeof choice>) {
              updateGroup(index, (item) => ({
                ...item,
                values: item.values.map((option, i) => (i === position ? { ...option, ...patch } : option)),
              }));
            }
            return (
              <div key={position} className="studio-choice">
                <label>
                  Choice {position + 1}
                  <input value={choice.name} onChange={(e) => setChoice({ name: e.target.value })} />
                </label>
                {/^colou?rs?$/i.test(group.name.trim()) && (
                  <label>
                    Linked photo
                    <select
                      value={choice.photoId ?? ''}
                      onChange={(e) => setChoice({ photoId: e.target.value || null })}
                    >
                      <option value="">Main photo</option>
                      {value.photos.map((photo, i) => (
                        <option key={photo.id} value={photo.id}>
                          Photo {i + 1}
                          {photo.alt && ' · ' + photo.alt}
                        </option>
                      ))}
                    </select>
                  </label>
                )}
                <label className="studio-check">
                  <input
                    type="checkbox"
                    checked={choice.available}
                    onChange={(e) => setChoice({ available: e.target.checked })}
                  />
                  Available
                </label>
                <button
                  aria-label={'Remove choice ' + (choice.name || position + 1)}
                  onClick={() =>
                    updateGroup(index, (item) => ({
                      ...item,
                      values: item.values.filter((_, i) => i !== position),
                    }))
                  }
                >
                  Remove choice
                </button>
              </div>
            );
          })}
          <div className="studio-actions">
            <button
              disabled={group.values.length >= 40}
              onClick={() =>
                updateGroup(index, (item) => ({
                  ...item,
                  values: [
                    ...item.values,
                    { name: nextLabel('Choice', item.values), available: true, photoId: null },
                  ],
                }))
              }
            >
              Add choice
            </button>
            <button onClick={() => setGroups((groups) => groups.filter((_, i) => i !== index))}>
              Remove group
            </button>
          </div>
        </fieldset>
      ))}
      <button
        disabled={value.options.length >= 8}
        onClick={() => setGroups((groups) => [...groups, { name: nextLabel('Option', groups), values: [] }])}
      >
        Add option group
      </button>
    </section>
  );
}

const measurementSuggestions = [
  'Chest', 'Bust', 'Waist', 'Hips', 'Neck circumference', 'Shoulder width',
  'Sleeve length', 'Upper arm circumference', 'Wrist circumference', 'Armhole depth',
  'Back waist length', 'Top length', 'Dress length', 'Skirt length',
  'Trouser length', 'Inseam', 'Rise', 'Thigh circumference', 'Knee circumference',
];

export function MeasurementFields({ value, edit }: FieldsProps) {
  const [field, setField] = useState('');
  const [error, setError] = useState('');
  const selected = new Set(value.requiredMeasurements.map(name => name.toLowerCase()));
  const suggestions = measurementSuggestions.filter(name => !selected.has(name.toLowerCase()));
  const atLimit = value.requiredMeasurements.length >= 32;
  function addField(input: string) {
    if (atLimit) return;
    const name = input.trim();
    if (!name || selected.has(name.toLowerCase())) {
      setError('Enter a new measurement name.');
      return;
    }
    edit((current) => ({ ...current, requiredMeasurements: [...current.requiredMeasurements, name] }));
    setField('');
    setError('');
  }
  return (
    <section className="studio-panel">
      <h2>Required measurements</h2>
      <p className="studio-hint">
        Choose the measurements this style needs or add your own. Leave empty for standard sizing.
      </p>
      <ul className="studio-tags">
        {value.requiredMeasurements.map((name) => (
          <li key={name}>
            {name}
            <button
              aria-label={'Remove measurement ' + name}
              onClick={() =>
                edit((current) => ({
                  ...current,
                  requiredMeasurements: current.requiredMeasurements.filter((item) => item !== name),
                }))
              }
            >
              Remove
            </button>
          </li>
        ))}
      </ul>
      <label>
        Suggested measurements
        <select value="" disabled={atLimit || suggestions.length === 0} onChange={event => addField(event.target.value)}>
          <option value="" disabled>{suggestions.length ? 'Select a measurement to add' : 'All suggestions added'}</option>
          {suggestions.map(name => <option key={name} value={name}>{name}</option>)}
        </select>
      </label>
      <div className="studio-inline">
        <label>
          Custom measurement name
          <input
            value={field}
            maxLength={80}
            disabled={atLimit}
            placeholder="e.g. Shoulder to elbow"
            onChange={(e) => setField(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter') {
                e.preventDefault();
                addField(field);
              }
            }}
          />
        </label>
        <button disabled={atLimit || !field.trim()} onClick={() => addField(field)}>
          Add field
        </button>
      </div>
      {error && <p role="alert">{error}</p>}
    </section>
  );
}
