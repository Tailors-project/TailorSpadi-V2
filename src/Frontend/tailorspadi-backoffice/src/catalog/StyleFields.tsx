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
            {categories
              .filter((item) => item.active || item.id === value.categoryId)
              .map((item) => (
                <option key={item.id} value={item.id}>
                  {item.name}
                </option>
              ))}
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
  const [failedFile, setFailedFile] = useState<File>();
  const [error, setError] = useState('');
  const [uploading, setUploading] = useState(false);
  async function upload(file: File) {
    setError('');
    setFailedFile(undefined);
    if (!['image/png', 'image/jpeg', 'image/webp'].includes(file.type)) {
      setError('Choose a PNG, JPEG or WebP image.');
      return;
    }
    onUploading(true);
    setUploading(true);
    try {
      const body = new FormData();
      body.append('file', file);
      const { data } = await api.post<{ id: string }>(`${stylesPath}/${styleId}/photos`, body);
      edit((current) => ({
        ...current,
        photos: [...current.photos, { id: data.id, alt: '', cropX: 50, cropY: 50 }],
      }));
    } catch (caught) {
      setError(problemText(caught));
      setFailedFile(file);
    } finally {
      setUploading(false);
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
      <p className="studio-hint">The first photo appears on the catalog card.</p>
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
          Upload photo
          <input
            type="file"
            accept="image/png,image/jpeg,image/webp"
            disabled={uploading}
            onChange={(e) => {
              const file = e.target.files?.[0];
              e.target.value = '';
              if (file) void upload(file);
            }}
          />
        </label>
      )}
      {error && (
        <p role="alert">
          {error} {failedFile && <button onClick={() => void upload(failedFile)}>Retry upload</button>}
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

export function MeasurementFields({ value, edit }: FieldsProps) {
  const [field, setField] = useState('');
  const [error, setError] = useState('');
  function addField() {
    const name = field.trim();
    if (!name || value.requiredMeasurements.some((item) => item.toLowerCase() === name.toLowerCase())) {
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
        Add the fields a customer needs for this garment. Leave empty for standard sizing.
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
      <div className="studio-inline">
        <label>
          Measurement name
          <input
            value={field}
            maxLength={80}
            placeholder="e.g. Sleeve length"
            onChange={(e) => setField(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter') {
                e.preventDefault();
                addField();
              }
            }}
          />
        </label>
        <button disabled={value.requiredMeasurements.length >= 32} onClick={addField}>
          Add field
        </button>
      </div>
      {error && <p role="alert">{error}</p>}
    </section>
  );
}
