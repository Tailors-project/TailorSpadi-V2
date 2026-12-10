import { useEffect, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'react-router-dom';

import { toProblem, useAuth, useTenant, type PublicStyle } from 'tailorspadi-shared';
import { useCart, type CartLine } from './CartProvider';
import { ProfilePicker } from './Measurements';

import { money, useShopQuery } from './shopApi';

type LineChanges = Partial<Pick<CartLine, 'quantity' | 'instructions' | 'profileId' | 'options'>> & {
  acceptPrice?: number;
};

export function CartLineEditor({
  line,
  currency,
  onRemoved,
  review,
}: {
  line: CartLine;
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
  const [note, setNote] = useState(line.instructions ?? '');
  const [error, setError] = useState('');
  const location = useLocation();
  useEffect(() => {
    setNote(line.instructions ?? '');
  }, [line.instructions]);
  useEffect(() => {
    if (selected) document.getElementById('line-' + line.id)?.scrollIntoView({ block: 'center' });
  }, [selected, line.id]);
  const style = useShopQuery<PublicStyle>(
    '/catalog/styles/' + encodeURIComponent(line.slug ?? ''),
    !line.isAvailable && !!line.slug,
  );
  const [replacements, setReplacements] = useState(line.options);
  useEffect(() => setReplacements(line.options), [line.options]);
  async function action(method: 'put' | 'delete' | 'post', suffix = '', body?: unknown) {
    setError('');
    try {
      await change({ method, path: '/' + line.id + suffix, body });
      if (method === 'delete') onRemoved(line);
    } catch (caught) {
      setError(toProblem(caught).title);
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
          {style.data?.orderable && (
            <fieldset>
              <legend>Choose replacement options</legend>
              {style.data.details.options.map((g) => (
                <label key={g.name}>
                  {g.name}
                  <select
                    value={replacements[g.name] ?? ''}
                    onChange={(e) => setReplacements({ ...replacements, [g.name]: e.target.value })}
                  >
                    <option value="">Select {g.name}</option>
                    {g.values.map((v) => (
                      <option key={v.name} value={v.name} disabled={!v.available}>
                        {v.name}
                        {!v.available && ' · Unavailable'}
                      </option>
                    ))}
                  </select>
                </label>
              ))}
              <button
                disabled={
                  busy ||
                  !style.data.details.options.every((g) =>
                    g.values.some((v) => v.available && v.name === replacements[g.name]),
                  )
                }
                onClick={() => {
                  const options = Object.fromEntries(
                    style.data!.details.options.map((group) => [group.name, replacements[group.name]]),
                  );
                  void save({ options });
                }}
              >
                Save replacement
              </button>
            </fieldset>
          )}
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
      {!!line.requiredMeasurements.length && (
        <div className="line-section">
          <h3>Measurements</h3>
          {review && <p>Shared with {tenant.name} when you place your order</p>}
          {Object.entries(line.measurements ?? {}).map(([name, value]) => (
            <span className="measurement-value" key={name}>
              {name} · {value} {line.unit}
            </span>
          ))}
          {!!line.missingMeasurements.length && <p>Still needed: {line.missingMeasurements.join(', ')}</p>}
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
                  onSelect={(profileId) => save({ profileId })}
                />
              )}
            </>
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
            <textarea rows={2} value={note} maxLength={1000} onChange={(e) => setNote(e.target.value)} />
          </label>
          {note !== (line.instructions ?? '') && (
            <button disabled={busy} onClick={() => void save({ instructions: note })}>
              Save instructions
            </button>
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
