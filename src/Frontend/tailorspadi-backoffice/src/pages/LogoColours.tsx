import { useRef, useState, type MouseEvent } from 'react';
import { suggestLogoPalette } from './logoPalette';

type ColourField = 'primaryColor' | 'secondaryColor';

function hexAt(data: Uint8ClampedArray, offset: number) {
  return '#' + Array.from(data.slice(offset, offset + 3), value =>
    value.toString(16).padStart(2, '0')).join('').toUpperCase();
}

export function LogoColours({ logo, onPick }: {
  logo: string;
  onPick: (field: ColourField, colour: string) => void;
}) {
  const pixels = useRef<ImageData | null>(null);
  const [field, setField] = useState<ColourField>('primaryColor');
  const [{ swatches, pair }, setPalette] = useState<ReturnType<typeof suggestLogoPalette>>({ swatches: [], pair: null });
  const [message, setMessage] = useState('');

  function load(image: HTMLImageElement) {
    const canvas = document.createElement('canvas');
    canvas.width = image.naturalWidth;
    canvas.height = image.naturalHeight;
    const context = canvas.getContext('2d');
    if (!context) return;
    context.drawImage(image, 0, 0);
    const bitmap = context.getImageData(0, 0, canvas.width, canvas.height);
    pixels.current = bitmap;
    setPalette(suggestLogoPalette(bitmap.data));
  }

  function pick(colour: string) {
    onPick(field, colour);
    setMessage((field === 'primaryColor' ? 'Primary' : 'Secondary') + ' colour set to ' + colour + '.');
  }

  function sample(event: MouseEvent<HTMLImageElement>) {
    const bitmap = pixels.current;
    if (!bitmap) return;
    const rect = event.currentTarget.getBoundingClientRect();
    const x = Math.min(bitmap.width - 1, Math.max(0, Math.floor((event.clientX - rect.left) * bitmap.width / rect.width)));
    const y = Math.min(bitmap.height - 1, Math.max(0, Math.floor((event.clientY - rect.top) * bitmap.height / rect.height)));
    const offset = (y * bitmap.width + x) * 4;
    if (bitmap.data[offset + 3]) pick(hexAt(bitmap.data, offset));
    else setMessage('That part is transparent. Choose a coloured part of the logo.');
  }

  return <>
    {pair && <section className="logo-pair" aria-label="Suggested shop colours">
      <h2 className="h6 fw-semibold">Suggested shop colours</h2>
      <div className="logo-pair-options">
        {([['Primary', pair.primary], ['Accent', pair.secondary]] as const).map(([label, colour]) =>
          <span key={label}><i aria-hidden="true" style={{ backgroundColor: colour }} />
            <span>{label}<small>{colour}</small></span>
          </span>)}
      </div>
      <button type="button" className="btn btn-outline-secondary" onClick={() => {
        onPick('primaryColor', pair.primary);
        onPick('secondaryColor', pair.secondary);
        setMessage('Suggested colours applied to your storefront preview.');
      }}>Use these colours</button>
    </section>}
    <details className="brand-sampling">
    <summary>Pick a colour from the logo</summary>
    <fieldset>
    <legend className="visually-hidden">Colour to change</legend>
    <div className="d-flex flex-wrap gap-3">
      {(['primaryColor', 'secondaryColor'] as const).map(name =>
        <label key={name}><input type="radio" name="logo-colour-target" checked={field === name}
          onChange={() => { setField(name); setMessage(''); }} /> {name === 'primaryColor' ? 'Primary' : 'Secondary'}</label>)}
    </div>
    <p className="small my-2">Tap the logo or choose a swatch below.</p>
    <img src={logo} alt="Logo preview" className="d-block" style={{ maxWidth: '100%', width: 'auto', maxHeight: 220, cursor: 'crosshair' }}
      onLoad={event => load(event.currentTarget)} onClick={sample} />
    <div className="d-flex flex-wrap gap-2 mt-2">
      {swatches.map(colour => <button key={colour} type="button" className="border rounded"
        style={{ backgroundColor: colour, width: 36, height: 36 }} aria-label={'Use logo colour ' + colour}
        title={colour} onClick={() => pick(colour)} />)}
    </div>
    </fieldset>
    </details>
    <span role="status" className="small">{message}</span>
  </>;
}
