import { useEffect, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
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
  if (result.isPending) return <p role="status">Loading style…</p>;
  if (result.isError)
    return toProblem(result.error).status === 404 ? (
      <section className="empty-state">
        <h1>Style unavailable</h1>
        <Link to="/styles">Browse styles</Link>
      </section>
    ) : (
      <Retry retry={() => void result.refetch()} />
    );
  return <Garment key={result.data.id} style={result.data} />;
}

function Garment({ style }: { style: PublicStyle }) {
  const { details } = style;
  const tenant = useTenant();
  const [params] = useSearchParams();
  const requested = params.get('color');
  const color = details.options.find((group) => /^(color|colour)s?$/i.test(group.name));
  const linked = color?.values.find((value) => value.name.toLowerCase() === requested?.toLowerCase());
  const [options, setOptions] = useState<Record<string, string>>(() => {
    const initial: Record<string, string> = {};
    for (const group of details.options) {
      const available = group.values.filter((value) => value.available);
      if (group === color && requested) {
        if (linked?.available) initial[group.name] = linked.name;
      } else if (available.length === 1) initial[group.name] = available[0].name;
    }
    return initial;
  });
  const [photoChoice, setPhotoChoice] = useState<string | null>(null);
  const [feedback, setFeedback] = useState('');
  const [added, setAdded] = useState(false);
  const [copyFallback, setCopyFallback] = useState('');
  const { change, busy } = useCart();
  const selectedColor = color && color.values.find((value) => value.name === options[color.name]);
  const photo =
    details.photos.find((item) => item.id === (photoChoice ?? selectedColor?.photoId)) ?? details.photos[0];
  const publicUrl = new URL(window.location.pathname, window.location.origin);
  if (selectedColor) publicUrl.searchParams.set('color', selectedColor.name);
  const contact = contactLink(
    tenant.whatsApp,
    tenant.phone,
    'Hi, I’m interested in ' + details.name + '. ' + publicUrl.href,
  );
  async function share() {
    try {
      if (navigator.share) await navigator.share({ title: details.name, url: publicUrl.href });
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
      await change({ method: 'post', path: '', body: { styleId: style.id, options, quantity: 1 } });
      setAdded(true);
    } catch (error) {
      setFeedback(toProblem(error).title);
    }
  }
  const complete = details.options.every((group) => options[group.name]);
  return (
    <section>
      <Link className="trail" to="/styles">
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
          {details.productionDays != null && <p>Estimated production time · {details.productionDays} days</p>}
          {requested && !linked?.available && !selectedColor && (
            <p role="status">{requested} is currently unavailable.</p>
          )}
          {details.options.map((group) => (
            <fieldset key={group.name}>
              <legend>{group.name}</legend>
              <div className="choices">
                {group.values.map((value) => (
                  <button
                    key={value.name}
                    disabled={!value.available}
                    aria-pressed={options[group.name] === value.name}
                    onClick={() => {
                      setOptions({ ...options, [group.name]: value.name });
                      if (group === color) setPhotoChoice(null);
                      setAdded(false);
                    }}
                  >
                    {value.name}
                    {!value.available && ' · Unavailable'}
                  </button>
                ))}
              </div>
            </fieldset>
          ))}
          {!!details.requiredMeasurements.length && (
            <p className="measurement-note">Measurements required before you place your order.</p>
          )}
          {!style.orderable && <p>Currently unavailable</p>}
          {style.orderable && !complete && <p>Choose your options to add this style.</p>}
          <button
            className="solid-action"
            disabled={!style.orderable || !complete || busy}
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
            {contact && <a href={contact}>Contact the tailor</a>}
            <button className="text-action" onClick={() => void share()}>
              {typeof navigator.share === 'function' ? 'Share style' : 'Copy link'}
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
