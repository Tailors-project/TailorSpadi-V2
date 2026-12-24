import { useState } from 'react';
import type { StyleDetails } from 'tailorspadi-shared';
import { ProtectedPhoto } from './ProtectedPhoto';
import { formatPrice } from './catalog';

export function StylePreview({ value, styleId }: { value: StyleDetails; styleId: string }) {
  const [mode, setMode] = useState<'card' | 'detail'>('card');
  const [photoId, setPhotoId] = useState<string | null>(null);
  const main = value.photos[0];
  const styleName = value.name || 'Untitled style';
  return (
    <section className="studio-panel">
      <h2>Mobile preview</h2>
      <div className="studio-switch" aria-label="Preview layout">
        <button aria-pressed={mode === 'card'} onClick={() => setMode('card')}>
          Catalog card
        </button>
        <button aria-pressed={mode === 'detail'} onClick={() => setMode('detail')}>
          Style page
        </button>
      </div>
      <div className="studio-phone">
        {mode === 'card' ? (
          <div className="studio-preview-grid">
            <button className="studio-preview-card" onClick={() => setMode('detail')}>
              <ProtectedPhoto styleId={styleId} name={styleName} photo={main} />
              <strong>{styleName}</strong>
              <small>{formatPrice(value.price)}</small>
              {!value.available && <small>Currently unavailable</small>}
            </button>
          </div>
        ) : (
          <>
            <ProtectedPhoto
              styleId={styleId}
              name={styleName}
              full
              photo={value.photos.find((item) => item.id === photoId) ?? main}
            />
            {value.photos.length > 1 && (
              <div className="studio-preview-gallery" aria-label="Garment photos">
                {value.photos.map((photo, index) => (
                  <button
                    key={photo.id}
                    aria-label={'View photo ' + (index + 1)}
                    aria-pressed={photo.id === (photoId ?? main?.id)}
                    onClick={() => setPhotoId(photo.id)}
                  >
                    <ProtectedPhoto styleId={styleId} name={styleName} photo={photo} />
                  </button>
                ))}
              </div>
            )}
            <div className="studio-preview-copy">
              <h3>{styleName}</h3>
              <strong>{formatPrice(value.price)}</strong>
              {value.previousPrice !== null && <del>{formatPrice(value.previousPrice)}</del>}
              {value.description && <p>{value.description}</p>}
              {value.productionDays !== null && <p>Production time · {value.productionDays} days</p>}
              {value.requiredMeasurements.length > 0 && (
                <p>Measurements are needed before sewing starts. You can provide them later.</p>
              )}
              <button disabled>{value.available ? 'Add to cart' : 'Currently unavailable'}</button>
            </div>
          </>
        )}
      </div>
    </section>
  );
}
