import { useEffect, useState } from 'react';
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

function DiscoveryPhoto({ src, alt, priority = false }: { src?: string; alt: string; priority?: boolean }) {
  const [failed, setFailed] = useState<string>();
  if (!src || src === failed) return <div className="discovery-no-photo">Photo unavailable</div>;
  return <img src={src} alt={alt} loading={priority ? 'eager' : 'lazy'}
    fetchPriority={priority ? 'high' : 'auto'} onError={() => setFailed(src)} />;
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

interface HeroSlide {
  key: string;
  name: string;
  alt: string;
  image: string;
  href?: string;
  shop?: string;
}

const starterSlides: HeroSlide[] = [samples[2], samples[0], samples[1]].map(sample => ({
  key: sample.file, name: sample.name, alt: sample.alt, image: sampleImage(sample.file),
}));

function HeroGallery({ slides }: { slides: HeroSlide[] }) {
  const [selectedKey, setSelectedKey] = useState<string>();
  const [playing, setPlaying] = useState(() => !window.matchMedia('(prefers-reduced-motion: reduce)').matches);
  const [hovered, setHovered] = useState(false);
  const [visible, setVisible] = useState(!document.hidden);
  const position = Math.max(0, slides.findIndex(item => item.key === selectedKey));
  const slide = slides[position];
  useEffect(() => {
    const change = () => setVisible(!document.hidden);
    document.addEventListener('visibilitychange', change);
    return () => document.removeEventListener('visibilitychange', change);
  }, []);
  const nextKey = slides[(position + 1) % slides.length].key;
  useEffect(() => {
    if (!playing || hovered || !visible || slides.length < 2) return;
    const timer = window.setTimeout(() => setSelectedKey(nextKey), 6500);
    return () => window.clearTimeout(timer);
  }, [playing, hovered, visible, slides.length, nextKey]);
  function navigate(step: number) {
    setPlaying(false);
    setSelectedKey(slides[(position + step + slides.length) % slides.length].key);
  }
  return (
    <figure className="hero-gallery" aria-label="Featured styles" onPointerEnter={event => { if (event.pointerType === 'mouse') setHovered(true); }}
      onPointerLeave={() => setHovered(false)} onFocusCapture={event => {
        if (!event.currentTarget.contains(event.relatedTarget) && event.target.matches(':focus-visible')) setPlaying(false);
      }}>
      <div className="hero-portrait">
        {slide.href ? <a href={slide.href} aria-label={'View ' + slide.name + ' at ' + slide.shop}>
          <DiscoveryPhoto src={slide.image} alt={slide.alt} priority />
        </a> : <DiscoveryPhoto src={slide.image} alt={slide.alt} priority />}
      </div>
      <figcaption>
        <div className="hero-slide-name" aria-live={playing ? 'off' : 'polite'}>
          {slide.href ? <a href={slide.href}>{slide.name} <span aria-hidden="true">&#x2197;</span></a> : <strong>{slide.name}</strong>}
          {slide.shop && <small>{slide.shop}</small>}
        </div>
        <div className="hero-controls">
          <button type="button" aria-label="Previous featured style" onClick={() => navigate(-1)}>&lsaquo;</button>
          <button type="button" aria-label={playing ? 'Pause rotation' : 'Play rotation'}
            onClick={() => setPlaying(current => !current)}>
            <svg viewBox="0 0 20 20" width="16" height="16" fill="currentColor" aria-hidden="true">
              <path d={playing ? 'M5 3h3v14H5zm7 0h3v14h-3z' : 'M5 3l12 7-12 7z'} />
            </svg>
          </button>
          <button type="button" aria-label="Next featured style" onClick={() => navigate(1)}>&rsaquo;</button>
        </div>
      </figcaption>
    </figure>
  );
}

export function PlatformLanding() {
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
          <a className="platform-wordmark" href="/">TailorSpadi</a>
          <a href="#discover">Explore styles</a>
          <a className="platform-login" href="/login">Sign in</a>
        </nav>
      </header>
      <main className="platform-width">
        <section className="platform-hero">
          <div className="platform-hero-copy">
            <h1>Discover made-to-measure style.</h1>
            <p>Browse the latest looks from independent tailors and visit their shops to make a style your own.</p>
            <div className="platform-actions"><a href="#discover">Explore styles</a><a href="/register">Start your business <span aria-hidden="true">&rarr;</span></a></div>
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
