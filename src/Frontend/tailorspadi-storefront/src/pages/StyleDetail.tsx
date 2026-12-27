import { fabricLabel } from 'tailorspadi-shared';
import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { GarmentPhoto, toProblem, useTenant, type PublicStyle } from 'tailorspadi-shared';
import { useCart } from './CartProvider';
import { Retry } from './Catalog';
import { contactLink, money, photoUrl, useShopQuery } from './shopApi';

export function StyleDetail() {
  const { slug } = useParams();
  useEffect(() => {
    window.scrollTo(0, 0);
  }, [slug]);
  const result = useShopQuery<PublicStyle>('/catalog/styles/' + encodeURIComponent(slug ?? ''));
  if (result.isPending || (result.isFetching && !result.isFetchedAfterMount)) return <p role="status">Loading style…</p>;
  if (result.isError)
    return toProblem(result.error).status === 404 ? (
      <section className="empty-state">
        <h1>Style unavailable</h1>
        <p>This style is no longer listed. Explore the rest of the collection.</p>
        <Link className="solid-action" to="/styles">Browse styles</Link>
      </section>
    ) : (
      <Retry retry={() => void result.refetch()} />
    );
  return <Garment key={result.data.id} style={result.data} />;
}

function Garment({ style }: { style: PublicStyle }) {
  const { details } = style;
  const tenant = useTenant();
  const [photoChoice, setPhotoChoice] = useState<string | null>(null);
  const [feedback, setFeedback] = useState('');
  const [added, setAdded] = useState(false);
  const [copyFallback, setCopyFallback] = useState('');
  const { change, busy } = useCart();
  const photo = details.photos.find(item => item.id === photoChoice) ?? details.photos[0];
  const publicUrl = new URL(window.location.pathname, window.location.origin);
  const contact = contactLink(
    tenant.whatsApp,
    tenant.phone,
    'Hi, I’m interested in ' + details.name + '. ' + publicUrl.href,
  );
  const canShare = typeof navigator.share === 'function';
  async function share() {
    try {
      if (canShare) await navigator.share({ title: details.name, url: publicUrl.href });
      else {
        await navigator.clipboard.writeText(publicUrl.href);
        setFeedback('Link copied.');
      }
    } catch (error) {
      if (error instanceof Error && error.name === 'AbortError') return;
      setCopyFallback(publicUrl.href);
    }
  }
  async function add() {
    setFeedback('');
    setAdded(false);
    try {
      await change({ method: 'post', path: '', body: { styleId: style.id, options: {}, quantity: 1 } });
      setAdded(true);
    } catch (error) {
      setFeedback(toProblem(error).title);
    }
  }
  return (
    <section>
      <Link className="page-action page-back" to="/styles">
        Browse styles
      </Link>
      <div className="product-layout">
        <div className="gallery">
          <GarmentPhoto name={details.name} src={photoUrl(style.id, photo?.id)} full />
          {details.photos.length > 1 && (
            <div className="thumbnails">
              {details.photos.map((p, i) => (
                <button
                  key={p.id}
                  aria-pressed={p.id === photo?.id}
                  onClick={() => setPhotoChoice(p.id)}
                  aria-label={'View photo ' + (i + 1)}
                >
                  <img src={photoUrl(style.id, p.id)} alt={p.alt || ''} />
                </button>
              ))}
            </div>
          )}
        </div>
        <div className="product-info">
          <h1>{details.name}</h1>
          <p className="price">
            {money(details.price, details.currency)}{' '}
            {details.previousPrice != null && <del>{money(details.previousPrice, details.currency)}</del>}
          </p>
          {details.description && <p className="description">{details.description}</p>}
          <p>{fabricLabel(details.fabricProvider)}</p>
          {details.fabricPrice != null && <p>Sewing ₦{((details.price ?? 0) - details.fabricPrice).toLocaleString('en-NG', { maximumFractionDigits: 2 })} · Fabric ₦{details.fabricPrice.toLocaleString('en-NG')}</p>}
          {details.measurementGuide && <p>{details.measurementGuide}</p>}
          {details.productionDays != null && <p>Estimated production time · {details.productionDays} days</p>}
          {!!details.requiredMeasurements.length && (
            <p className="measurement-note">Measurements are needed before sewing starts. You can provide them later.</p>
          )}
          {!style.orderable && <p>Currently unavailable</p>}
          <button
            className="solid-action"
            disabled={!style.orderable || busy}
            onClick={() => void add()}
          >
            Add to cart
          </button>
          {added && (
            <div className="notice" role="status">
              Added to cart. <Link to="/cart">View cart</Link>
            </div>
          )}
          <div className="secondary-actions">
            {contact && (
              <a className="style-action" href={contact}>
                <svg viewBox="0 0 24 24" aria-hidden="true">
                  <path d="M5 4h14a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H9l-6 4V6a2 2 0 0 1 2-2Z" />
                  <path d="M7.5 9h9m-9 4h6" />
                </svg>
                Contact the tailor
              </a>
            )}
            <button type="button" className="style-action" onClick={() => void share()}>
              <svg viewBox="0 0 24 24" aria-hidden="true">
                {canShare ? <path d="M12 15V3m-4 4 4-4 4 4M6 11H4v10h16V11h-2" />
                  : <path d="m10 14 4-4m-5 2-2 2a3.5 3.5 0 0 0 5 5l3-3m0-4 2-2a3.5 3.5 0 0 0-5-5L9 8" />}
              </svg>
              {canShare ? 'Share style' : 'Copy link'}
            </button>
          </div>
          <p aria-live="polite">{feedback}</p>
          {copyFallback && (
            <label>
              Copy style link
              <input readOnly value={copyFallback} onFocus={(e) => e.target.select()} />
            </label>
          )}
        </div>
      </div>
    </section>
  );
}
