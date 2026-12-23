import { useEffect, useState } from 'react';
import './hero-gallery.css';

export function DiscoveryPhoto({ src, alt, priority = false }: { src?: string; alt: string; priority?: boolean }) {
  const [failed, setFailed] = useState<string>();
  if (!src || src === failed) return <div className="discovery-no-photo">Photo unavailable</div>;
  return <img src={src} alt={alt} loading={priority ? 'eager' : 'lazy'}
    fetchPriority={priority ? 'high' : 'auto'} onError={() => setFailed(src)} />;
}

export interface HeroSlide {
  key: string;
  name: string;
  alt: string;
  image: string;
  href?: string;
  shop?: string;
  price?: string;
}

export function HeroGallery({ slides }: { slides: HeroSlide[] }) {
  const [selectedKey, setSelectedKey] = useState<string>();
  const [playing, setPlaying] = useState(() => !window.matchMedia?.('(prefers-reduced-motion: reduce)').matches);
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
  function preview(step: number) {
    if (slides.length < 3) return null;
    const adjacent = slides[(position + step + slides.length) % slides.length];
    return <button type="button" className="hero-preview" aria-label={'Show ' + adjacent.name}
      onClick={() => navigate(step)}>
      <DiscoveryPhoto src={adjacent.image} alt="" />
    </button>;
  }
  return (
    <figure className="hero-gallery" aria-label="Featured styles" onPointerEnter={event => { if (event.pointerType === 'mouse') setHovered(true); }}
      onPointerLeave={() => setHovered(false)} onFocusCapture={event => {
        if (!event.currentTarget.contains(event.relatedTarget) && event.target.matches(':focus-visible')) setPlaying(false);
      }}>
      <div className="hero-strip">
        {preview(-1)}
        <div className="hero-portrait">
          {slide.href ? <a href={slide.href} aria-label={'View ' + slide.name + (slide.shop ? ' at ' + slide.shop : '')}>
            <DiscoveryPhoto key={slide.key} src={slide.image} alt={slide.alt} priority />
          </a> : <DiscoveryPhoto key={slide.key} src={slide.image} alt={slide.alt} priority />}
        </div>
        {preview(1)}
      </div>
      <figcaption>
        <div className="hero-slide-name" aria-live={playing ? 'off' : 'polite'}>
          {slide.href ? <a href={slide.href}>{slide.name} <span aria-hidden="true">&#x2197;</span></a> : <strong>{slide.name}</strong>}
          {(slide.shop || slide.price) && <small>{slide.shop || slide.price}</small>}
        </div>
        {slides.length > 1 && <div className="hero-controls">
          <button type="button" aria-label="Previous featured style" onClick={() => navigate(-1)}>&lsaquo;</button>
          <button type="button" aria-label={playing ? 'Pause rotation' : 'Play rotation'}
            onClick={() => setPlaying(current => !current)}>
            <svg viewBox="0 0 20 20" width="16" height="16" fill="currentColor" aria-hidden="true">
              <path d={playing ? 'M5 3h3v14H5zm7 0h3v14h-3z' : 'M5 3l12 7-12 7z'} />
            </svg>
          </button>
          <button type="button" aria-label="Next featured style" onClick={() => navigate(1)}>&rsaquo;</button>
        </div>}
      </figcaption>
    </figure>
  );
}
