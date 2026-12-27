import { useEffect, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'react-router-dom';

import { toProblem, useAuth, useTenant } from 'tailorspadi-shared';
import { useCart, type CartLine } from './CartProvider';
import { fabricLabel, measurementDue } from 'tailorspadi-shared';
import { ProfilePicker } from './Measurements';

import { money } from './shopApi';

type LineChanges = Partial<Pick<CartLine, 'quantity' | 'instructions' | 'profileId' | 'options'>> & {
  acceptPrice?: number;
  defer?: boolean;
};

export function CartLineEditor({
  line,
  note,
  onNoteChange,
  hasUnsavedNotes,
  currency,
  onRemoved,
  review,
}: {
  line: CartLine;
  note: string;
  onNoteChange: (note?: string) => void;
  hasUnsavedNotes: boolean;
  currency: string;
  onRemoved: (line: CartLine) => void;
  review: boolean;
}) {
  const { change, busy } = useCart();
  const { session } = useAuth();
  const tenant = useTenant();
  const [params] = useSearchParams();
  const requestedLine = params.get('item') ?? '';
  const selected = requestedLine === line.id || !!line.mergedLineIds?.includes(requestedLine);
  const [showProfiles, setShowProfiles] = useState(selected);
  const [error, setError] = useState('');
  const location = useLocation();
  useEffect(() => {
    if (selected) document.getElementById('line-' + line.id)?.scrollIntoView({ block: 'center' });
  }, [selected, line.id]);
  async function action(method: 'put' | 'delete' | 'post', suffix = '', body?: LineChanges) {
    setError('');
    try {
      await change({ method, path: '/' + line.id + suffix, body });
      if (body?.instructions === note) onNoteChange();
      if (method === 'delete') onRemoved(line);
      return true;
    } catch (caught) {
      setError(toProblem(caught).title);
      return false;
    }
  }
  function save(patch: LineChanges) {
    return action('put', '', {
      quantity: line.quantity,
      instructions: line.instructions,
      profileId: line.profileId,
      options: line.options,
      ...patch,
    });
  }
  const returnPath = location.pathname + '?item=' + line.id;
  return (
    <article id={'line-' + line.id} className="cart-item">
      <div className="item-head">
        <div>
          <h2>{line.styleName}</h2>
          <p>
            {Object.entries(line.options)
              .map(([key, value]) => key + ' · ' + value)
              .join(' / ')}
          </p>
        </div>
        <strong>{money(line.currentPrice ?? line.acceptedPrice, currency)}</strong>
      </div>
      {!line.isAvailable && (
        <div className="notice">
          <strong>Unavailable</strong>
        </div>
      )}
      {line.priceChanged && line.currentPrice != null && (
        <div className="notice">
          Price changed from {money(line.acceptedPrice, currency)} to {money(line.currentPrice, currency)}.{' '}
          <button disabled={busy} onClick={() => void save({ acceptPrice: line.currentPrice! })}>
            Accept new price
          </button>
        </div>
      )}
      {!review && (
        <div className="quantity-row">
          <div className="quantity-control">
            <button
              disabled={busy || line.quantity <= 1}
              aria-label={'Decrease quantity of ' + line.styleName}
              onClick={() => void save({ quantity: line.quantity - 1 })}
            >
              −
            </button>
            <span aria-label="Quantity">{line.quantity}</span>
            <button
              disabled={busy}
              aria-label={'Increase quantity of ' + line.styleName}
              onClick={() => void save({ quantity: line.quantity + 1 })}
            >
              +
            </button>
          </div>
          <button className="text-action" disabled={busy} onClick={() => void action('delete')}>
            Remove
          </button>
        </div>
      )}
      <p>{fabricLabel(line.fabricProvider)}</p>
      {line.defer && <p>Measurements will be provided later.</p>}
      {line.wearer && <p>For {line.wearer}</p>}
      {line.measurementGuide && <p>{line.measurementGuide}</p>}
      {line.profileId && !line.defer && measurementDue(line.confirmedAtUtc) && <p>Review this profile before ordering. Change profile to confirm, edit or provide measurements later.</p>}
      {(session || !!line.requiredMeasurements.length) && (
        <div className="line-section">
          <h3>Measurements</h3>
          {review && <p>Shared with {tenant.name} when you place your order</p>}
          {Object.entries(line.measurements ?? {}).map(([name, value]) => (
            <span className="measurement-value" key={name}>
              {name} · {value} {line.unit}
            </span>
          ))}
          {!!line.missingMeasurements?.length && <p>Still needed: {line.missingMeasurements.join(', ')}</p>}
          {session ? (
            <>
              {!showProfiles && (
                <button disabled={busy} onClick={() => setShowProfiles(true)}>
                  {line.profileId ? 'Change profile' : 'Add measurements'}
                </button>
              )}
              {showProfiles && (
                <ProfilePicker
                  selected={line.profileId}
                  required={line.requiredMeasurements}
                  busy={busy}
                  deferred={line.defer}
                  onSelect={(profileId, defer = false) => save({ profileId, defer })}
                />
              )}
            </>
          ) : hasUnsavedNotes ? (
            <p>Save or discard your garment instructions before signing in to add measurements.</p>
          ) : (
            <Link to={'/customer/login?returnTo=' + encodeURIComponent(returnPath)}>
              Sign in to add measurements
            </Link>
          )}
        </div>
      )}
      {review ? (
        <>
          <p>Quantity · {line.quantity}</p>
          {line.instructions && <p>Instructions · {line.instructions}</p>}
        </>
      ) : (
        <>
          <label className="line-section">
            Instructions for this garment
            <textarea rows={2} value={note} maxLength={1000} readOnly={busy}
              onChange={e => onNoteChange(e.target.value === (line.instructions ?? '') ? undefined : e.target.value)} />
          </label>
          {note !== (line.instructions ?? '') && (
            <div className="action-row">
              <button disabled={busy} onClick={() => void save({ instructions: note })}>Save instructions</button>
              <button disabled={busy} onClick={() => { setError(''); onNoteChange(); }}>Discard instructions</button>
            </div>
          )}
          <div className="action-row">
            <button disabled={busy} onClick={() => void action('post', '/duplicate')}>
              Add another like this
            </button>
            {line.quantity > 1 && (
              <button disabled={busy} onClick={() => void action('post', '/split')}>
                Customize one
              </button>
            )}
          </div>
        </>
      )}
      {error && (
        <p className="notice" role="alert">
          {error}
        </p>
      )}
    </article>
  );
}
