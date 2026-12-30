import { useState } from 'react';

export function DesignPhotos({ photos, change, limit = 3 }: {
  photos: string[]; change?: (photos: string[]) => void; limit?: number;
}) {
  const [reading, setReading] = useState(false);
  const [error, setError] = useState('');
  if (!change && !photos.length) return null;
  return <div className="design-photos">
    {change && <label>Reference photos (optional)
      <input type="file" accept="image/png,image/jpeg,image/webp" disabled={photos.length >= limit}
        onChange={e => {
          const input = e.currentTarget;
          const file = input.files?.[0];
          if (!file || reading) return;
          input.value = '';
          setError('');
          if (file.size > 1_000_000) return setError('Choose a JPEG, PNG or WebP up to 1 MB.');
          const reader = new FileReader();
          setReading(true);
          input.setCustomValidity('Wait for the photo to finish loading.');
          reader.onload = () => change([...photos, String(reader.result)]);
          reader.onerror = () => setError('Could not read that photo.');
          reader.onloadend = () => { input.setCustomValidity(''); setReading(false); };
          reader.readAsDataURL(file);
        }} />
      <small>{limit === 1 ? 'One private photo, up to 1 MB.' : 'Up to three private photos per request or order, 1 MB each.'}</small>
    </label>}
    {error && <p role="alert">{error}</p>}
    {photos.map((src, i) => <figure key={i}>
      <img loading="lazy" alt={'Design reference ' + (i + 1)} src={src} />
      {change && <button type="button" disabled={reading} onClick={() => change(photos.filter((_, j) => j !== i))}>Remove photo {i + 1}</button>}
    </figure>)}
  </div>;
}
