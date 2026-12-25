import { Checkout } from './Checkout';
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import { toProblem } from 'tailorspadi-shared';
import { useCart, type CartLine } from './CartProvider';
import { CartLineEditor } from './CartLineEditor';
import { money } from './shopApi';
import { Retry } from './Catalog';

export function CartPage({ review = false }: { review?: boolean }) {
  const { cart, change, busy, refreshing, mergeBlocked, notes, updateNote } = useCart();
  const client = useQueryClient();
  const [removed, setRemoved] = useState<CartLine | null>(null);
  const [error, setError] = useState('');
  useEffect(() => {
    void client.invalidateQueries({ queryKey: ['cart'] });
  }, [client, review]);
  if (cart.isPending) return <p role="status">Loading cart…</p>;
  if (cart.isError) return <Retry retry={() => void cart.refetch()} />;
  const data = cart.data;
  const available = data.items.filter((i) => i.isAvailable && !i.priceChanged);
  const count = available.reduce((sum, i) => sum + i.quantity, 0);
  const items = review ? available : data.items;
  const unsaved = data.items.find(line =>
    notes[line.id] !== undefined && notes[line.id] !== (line.instructions ?? ''),
  );
  async function undo() {
    if (!removed) return;
    try {
      await change({ method: 'post', path: '/' + removed.id + '/restore' });
      setRemoved(null);
      setError('');
    } catch (caught) {
      setError(toProblem(caught).title);
    }
  }
  return (
    <section className={items.length ? undefined : 'cart-empty'}>
      {items.length > 0 && <div className="section-title">
        <h1>{review ? 'Review your garments' : 'Your cart'}</h1>
        <Link className="page-action" to={review ? '/cart' : '/styles'}>{review ? 'Edit cart' : 'Browse styles'}</Link>
      </div>}
      {mergeBlocked && (
        <div className="notice" role="status">
          Your saved cart is too full to include your guest items. Remove some items, then try again.{' '}
          <button disabled={busy || refreshing} onClick={() => void cart.refetch()}>Retry merge</button>
        </div>
      )}
      {removed && (
        <div className="notice" role="status">
          {removed.styleName} removed.{' '}
          <button className="text-action" disabled={busy} onClick={() => void undo()}>
            Undo
          </button>
        </div>
      )}
      {error && <p role="alert">{error}</p>}
      {items.length ? (
        <div className="cart-layout">
          <div>
            {items.map((line) => (
              <CartLineEditor
                key={line.id}
                line={line}
                note={notes[line.id] ?? line.instructions ?? ''}
                onNoteChange={value => updateNote(line.id, value)}
                hasUnsavedNotes={!!unsaved}
                review={review}
                currency={data.currency}
                onRemoved={setRemoved}
              />
            ))}
          </div>
          <aside className="cart-summary">
            <h2>{review ? 'Review summary' : 'Cart summary'}</h2>
            <p>
              Available garments <strong>{count}</strong>
            </p>
            <p>
              Total <strong>{money(data.total, data.currency)}</strong>
            </p>
            {review ? (
              unsaved ? <Link className="page-action" to="/cart">Save or discard your instructions</Link>
                : <Checkout items={available} report={setError} />
            ) : unsaved ? (
              <p role="status">
                <a href={'#line-' + unsaved.id}>Save or discard your instructions for {unsaved.styleName}</a> before continuing.
              </p>
            ) : busy ? (
              <p role="status">Updating your cart…</p>
            ) : count ? (
              <Link className="solid-action" to="/cart/review">
                Continue with {count} available {count === 1 ? 'item' : 'items'}
              </Link>
            ) : (
              <button disabled>Continue to review</button>
            )}
          </aside>
        </div>
      ) : (
        <div className="cart-empty-panel">
          <h1>{review ? 'No garments ready to review' : 'Your cart is empty'}</h1>
          <p>{review ? 'Open your cart to check item availability and prices.' : 'Browse the collection and add a style you’d like your tailor to make.'}</p>
          <Link className="solid-action" to={review ? '/cart' : '/styles'}>
            {review ? 'Return to cart' : 'Browse styles'}
          </Link>
        </div>
      )}
    </section>
  );
}
