import { DiscoveryPhoto, HeroGallery, type HeroSlide } from './HeroGallery';
import { useQuery } from '@tanstack/react-query';
import type { StylePhoto } from 'tailorspadi-shared';
import { money, photoUrl } from './shopApi';
import './landing.css';

interface DiscoveryStyle {
  id: string;
  name: string;
  slug: string;
  shopName: string;
  shopUrl: string;
  price: number | null;
  currency: string;
  cover: StylePhoto | null;
}

const samples = [
  { file: 'ivory-senator', name: 'Ivory Senator Set', alt: 'Ivory tunic with matching tailored trousers' },
  { file: 'copper-aso-oke', name: 'Copper Aso Oke Ensemble', alt: 'Copper and gold woven wrapper with a matching gele' },
  { file: 'forest-agbada', name: 'Forest Embroidered Agbada', alt: 'Forest green agbada with gold embroidery' },
];

function sampleImage(file: string) {
  return import.meta.env.BASE_URL + 'style-gallery/' + file + '.webp';
}

function shopOrigin(style: DiscoveryStyle) {
  const shop = new URL(style.shopUrl);
  // Both development apps share the API, but public shop pages are served by storefront Vite.
  if (import.meta.env.DEV && window.location.port === '5173') {
    shop.port = window.location.port;
    shop.protocol = window.location.protocol;
  }
  return shop.origin;
}

function ShopStyleCard({ style }: { style: DiscoveryStyle }) {
  const origin = shopOrigin(style);
  const cover = style.cover;
  return (
    <a className="discovery-card" href={origin + '/styles/' + encodeURIComponent(style.slug)}>
      <DiscoveryPhoto src={cover ? origin + photoUrl(style.id, cover.id) : undefined} alt={cover?.alt || style.name} />
      <div className="discovery-caption">
        <h3>{style.name}</h3>
        <div className="discovery-byline"><span>{style.shopName}</span><strong>{money(style.price, style.currency)}</strong></div>
      </div>
    </a>
  );
}

const starterSlides: HeroSlide[] = [samples[2], samples[0], samples[1]].map(sample => ({
  key: sample.file, name: sample.name, alt: sample.alt, image: sampleImage(sample.file),
}));

import { usePlatform } from 'tailorspadi-shared';

export function PlatformLanding() {
  const platform = usePlatform();
  const feed = useQuery({
    queryKey: ['platform', 'latest-styles'],
    queryFn: async ({ signal }): Promise<DiscoveryStyle[]> => {
      const response = await fetch('/api/discover/styles', { signal });
      if (!response.ok) throw new Error('Styles unavailable');
      return response.json();
    },
    refetchInterval: 60_000,
  });
  const live = feed.data ?? [];
  const featured: HeroSlide[] = live.flatMap(style => {
    if (!style.cover) return [];
    const origin = shopOrigin(style);
    return [{ key: style.id, name: style.name, shop: style.shopName, alt: style.cover.alt || style.name,
      href: origin + '/styles/' + encodeURIComponent(style.slug), image: origin + photoUrl(style.id, style.cover.id) }];
  });
  const slides = featured.length < 2 ? [...featured, ...starterSlides] : featured;
  const initialLoad = feed.isPending && !feed.isFetched;
  const showRetry = feed.isError || (feed.isFetching && feed.isFetched && !feed.data);
  return (
    <div className="platform-landing">
      <a className="skip-link" href="#discover">Skip to styles</a>
      <header className="platform-header">
        <nav className="platform-width" aria-label="Platform navigation">
          <a className="platform-wordmark" style={{ minWidth: 0, overflowWrap: "anywhere", whiteSpace: "normal" }} href="/">{platform?.logo && <img alt="" height={32} style={{ maxWidth: '3rem', objectFit: 'contain' }} src={'data:image/png;base64,' + platform.logo} />}{platform?.name || 'TailorSpadi'}</a>
          <a href="#discover">Explore styles</a>
          <a className="platform-login" href="/login">Sign in</a>
        </nav>
      </header>
      <main className="platform-width">
        <section className="platform-hero">
          <div className="platform-hero-copy">
            <h1>Discover <em>made-to-measure</em> style.</h1>
            <p>Browse the latest looks from independent tailors and visit their shops to make a style your own.</p>
            <div className="platform-actions"><a href="#discover">Explore styles</a>{platform?.registration !== false && <a href="/register">Start your business <span aria-hidden="true">&rarr;</span></a>}</div>
          </div>
          <HeroGallery slides={slides} />
        </section>
        <section id="discover" className="platform-collection" aria-labelledby="collection-title">
          <h2 id="collection-title">{live.length || initialLoad ? 'Latest styles' : 'Style inspiration'}</h2>
          {initialLoad && <p role="status">Loading the latest styles...</p>}
          {showRetry && <div className="collection-notice">
            <span role="status">The latest styles could not be refreshed.</span>
            <button type="button" disabled={feed.isFetching} onClick={() => void feed.refetch()}>
              <svg viewBox="0 0 24 24" width="17" height="17" aria-hidden="true">
                <path d="M20 4v6h-6m5.2-1.1a8 8 0 1 0 .2 6" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" />
              </svg>
              {feed.isFetching ? 'Refreshing...' : 'Try again'}
            </button>
          </div>}
          {live.length > 0 ? <div className="discovery-grid">{live.map(style => <ShopStyleCard style={style} key={style.id} />)}</div>
            : !initialLoad && <>
              <p>A starter collection of tailoring ideas.</p>
              <div className="discovery-grid">{samples.map(sample => (
                <article className="discovery-card" key={sample.file}>
                  <img src={sampleImage(sample.file)} loading="lazy" alt={sample.alt} />
                  <div className="discovery-caption"><h3>{sample.name}</h3></div>
                </article>
              ))}</div>
            </>}
        </section>
      </main>
    </div>
  );
}
