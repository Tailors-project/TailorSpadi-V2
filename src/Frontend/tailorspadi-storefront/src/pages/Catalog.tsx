import { useEffect, useLayoutEffect, useRef } from 'react';
import { Link, useLocation, useNavigationType, useSearchParams } from 'react-router-dom';
import { GarmentPhoto, useTenant, type PublicStyle } from 'tailorspadi-shared';
import { contactLink, money, photoUrl, useShopQuery, type Category, type StylePage } from './shopApi';

export function Retry({ retry }: { retry: () => void }) {
  return (
    <div className="notice" role="alert">
      Something went wrong.{' '}
      <button className="text-action" onClick={retry}>
        Try again
      </button>
    </div>
  );
}

export function StyleGrid({ items }: { items: PublicStyle[] }) {
  return (
    <div className="garment-grid">
      {items.map((style) => {
        const { details } = style;
        const photo = details.photos[0];
        return (
          <Link className="garment-card" key={style.id} to={'/styles/' + encodeURIComponent(style.slug)}>
            <GarmentPhoto
              name={details.name}
              src={photoUrl(style.id, photo?.id)}
              cropX={photo?.cropX}
              cropY={photo?.cropY}
            />
            <div className="garment-caption">
              <h3>{details.name}</h3>
              <span>{money(details.price, details.currency)}</span>
            </div>
            {!style.orderable && <small>Currently unavailable</small>}
          </Link>
        );
      })}
    </div>
  );
}

export function ShopHome() {
  const tenant = useTenant();
  const featured = useShopQuery<StylePage>('/catalog/styles?sort=featured&pageSize=6');
  const needsLatest = !!featured.data && featured.data.items.length === 0;
  const latest = useShopQuery<StylePage>('/catalog/styles?sort=latest&pageSize=6', needsLatest);
  const result = needsLatest ? latest : featured;
  const styles = result.data?.items ?? [];
  const lead = styles[0];
  const hero = lead?.details.photos[0];
  const contact = contactLink(tenant.whatsApp, tenant.phone);
  return (
    <>
      <section className={'shop-intro' + (hero ? ' with-photo' : '')}>
        <div className="intro-copy">
          {tenant.logoUrl && <img className="brand-seal" src={tenant.logoUrl} alt={tenant.name + ' logo'} />}
          <h1>{tenant.name}</h1>
          {tenant.description && <p>{tenant.description}</p>}
          {result.data &&
            (styles.length ? (
              <Link className="solid-action" to="/styles">
                Browse styles
              </Link>
            ) : (
              <>
                <h2>Our collection is coming soon</h2>
                {contact && (
                  <a className="solid-action" href={contact}>
                    Contact the tailor
                  </a>
                )}
              </>
            ))}
        </div>
        {hero && (
          <Link
            className="hero-photo"
            to={'/styles/' + lead.slug}
            aria-label={'Explore ' + lead.details.name}
          >
            <img
              src={photoUrl(lead.id, hero.id)}
              alt={hero.alt || lead.details.name}
              style={{ objectPosition: hero.cropX + '% ' + hero.cropY + '%' }}
            />
            <span>{lead.details.name}</span>
          </Link>
        )}
      </section>
      {result.isPending && <p role="status">Loading collection…</p>}
      {result.isError && <Retry retry={() => void result.refetch()} />}
      {styles.length > 0 && (
        <section className="collection">
          <div className="section-title">
            <h2>{needsLatest ? 'Latest styles' : 'Featured styles'}</h2>
            <Link to="/styles">View all styles</Link>
          </div>
          <StyleGrid items={styles} />
        </section>
      )}
      <footer className="shop-footer">
        <strong>{tenant.name}</strong>
        <span>{[tenant.city, tenant.state, tenant.country].filter(Boolean).join(', ')}</span>
        {contact && <a href={contact}>Contact the tailor</a>}
      </footer>
    </>
  );
}

// Keep history-entry positions in memory, including when the detail page unmounts the listing.
const positions = new Map<string, number>();
export function Catalog() {
  const [params, setParams] = useSearchParams();
  const { key } = useLocation();
  const navType = useNavigationType();
  const restored = useRef('');
  const categories = useShopQuery<Category[]>('/catalog/categories');
  const result = useShopQuery<StylePage>('/catalog/styles?' + params.toString());
  const page = Number(params.get('page')) || 1;
  const activeFilters = params.has('categoryId') || params.has('available');
  function update(name: string, value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set(name, value);
    else next.delete(name);
    if (name !== 'page') next.delete('page');
    setParams(next, { replace: name === 'search' });
  }
  useLayoutEffect(() => {
    if (!result.data || restored.current === key) return;
    restored.current = key;
    if (navType === 'POP') window.scrollTo(0, positions.get(key) ?? 0);
  }, [key, navType, result.data]);
  useEffect(() => {
    const remember = () => positions.set(key, window.scrollY);
    window.addEventListener('scroll', remember, { passive: true });
    return () => window.removeEventListener('scroll', remember);
  }, [key]);
  return (
    <section>
      <h1>Browse styles</h1>
      <div className="catalog-tools">
        <label>
          Search styles
          <input
            type="search"
            placeholder="Search by style name"
            value={params.get('search') ?? ''}
            onChange={(e) => update('search', e.target.value)}
          />
        </label>
        <label>
          Category
          <select
            value={params.get('categoryId') ?? ''}
            onChange={(e) => update('categoryId', e.target.value)}
          >
            <option value="">All categories</option>
            {categories.data?.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>
        </label>
        <label>
          Sort by
          <select value={params.get('sort') ?? 'latest'} onChange={(e) => update('sort', e.target.value)}>
            <option value="latest">Newest first</option>
            <option value="name">Style name</option>
            <option value="price-asc">Price: low to high</option>
            <option value="price-desc">Price: high to low</option>
          </select>
        </label>
      </div>
      <div className="filter-row">
        <label>
          <input
            type="checkbox"
            checked={params.has('available')}
            onChange={(e) => update('available', e.target.checked ? 'true' : '')}
          />{' '}
          Available to order
        </label>
        {result.data && (
          <span>
            {result.data.total} {result.data.total === 1 ? 'style' : 'styles'}
          </span>
        )}
      </div>
      {result.isPending ? (
        <p role="status">Loading styles…</p>
      ) : result.isError ? (
        <Retry retry={() => void result.refetch()} />
      ) : result.data.items.length ? (
        <StyleGrid items={result.data.items} />
      ) : (
        <div className="empty-state">
          <h2>No matching styles</h2>
          <p>Try a different search{activeFilters ? ' or clear your filters' : ''}.</p>
          {activeFilters && (
            <button
              onClick={() => {
                const next = new URLSearchParams(params);
                ['available', 'categoryId', 'page'].forEach((k) => next.delete(k));
                setParams(next);
              }}
            >
              Clear filters
            </button>
          )}
        </div>
      )}
      {result.data && result.data.total > result.data.pageSize && (
        <nav className="action-row" aria-label="Catalog pages">
          <button disabled={page <= 1} onClick={() => update('page', String(page - 1))}>
            Previous
          </button>
          <span>Page {page}</span>
          <button
            disabled={page * result.data.pageSize >= result.data.total}
            onClick={() => update('page', String(page + 1))}
          >
            Next
          </button>
        </nav>
      )}
    </section>
  );
}
