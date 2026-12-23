/// <reference types="vite/client" />
import { useEffect, useState, type ReactNode } from 'react';
import './StyleForm.css';

interface StyleSlide {
  name: string;
  image: string;
  alt: string;
}

const starterSlides: StyleSlide[] = [
  { name: 'Forest agbada', image: '/style-gallery/forest-agbada.webp', alt: 'Forest green agbada with gold embroidery and a matching cap.' },
  { name: 'Copper aso oke', image: '/style-gallery/copper-aso-oke.webp', alt: 'Copper aso oke with woven stripes.' },
  { name: 'Ivory senator', image: '/style-gallery/ivory-senator.webp', alt: 'Ivory senator tunic with matching tailored trousers.' },
];

const safeImage = /^\/(?:api\/style-gallery\/[a-f0-9-]{36}\/image|style-gallery\/[\w-]+\.webp)$/i;

function isSlide(value: unknown): value is StyleSlide {
  if (!value || typeof value !== 'object') return false;
  const slide = value as Partial<StyleSlide>;
  return typeof slide.name === 'string' && Boolean(slide.name.trim()) &&
    typeof slide.alt === 'string' && typeof slide.image === 'string' &&
    safeImage.test(slide.image);
}

export function StyleForm({ children }: { children: ReactNode }) {
  const [gallery, setGallery] = useState<StyleSlide[]>([]);
  const [failedImages, setFailedImages] = useState<string[]>([]);
  const available = gallery.filter(slide => !failedImages.includes(slide.image));
  const slides = available.length ? available : starterSlides.filter(slide => !failedImages.includes(slide.image));
  const [index, setIndex] = useState(0);
  const [paused, setPaused] = useState(false);
  const [reducedMotion, setReducedMotion] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    async function load() {
      try {
        const response = await fetch('/api/style-gallery', { cache: 'no-store', signal: controller.signal });
        if (!response.ok) return;
        const data: unknown = await response.json();
        if (Array.isArray(data) && !controller.signal.aborted) setGallery(data.filter(isSlide));
      } catch {
        // The form remains usable when the optional gallery is unavailable.
      }
    }
    void load();
    const refresh = () => { if (!document.hidden) void load(); };
    const timer = window.setInterval(refresh, 15000);
    document.addEventListener('visibilitychange', refresh);
    return () => {
      controller.abort();
      window.clearInterval(timer);
      document.removeEventListener('visibilitychange', refresh);
    };
  }, []);

  useEffect(() => {
    const preference = window.matchMedia?.('(prefers-reduced-motion: reduce)');
    if (!preference) return;
    const update = () => setReducedMotion(preference.matches);
    update();
    preference.addEventListener('change', update);
    return () => preference.removeEventListener('change', update);
  }, []);

  useEffect(() => {
    if (slides.length < 2 || paused || reducedMotion) return;
    const timer = window.setInterval(() => {
      if (!document.hidden) setIndex(current => (current + 1) % slides.length);
    }, 8000);
    return () => window.clearInterval(timer);
  }, [slides.length, reducedMotion, paused]);

  const slide = slides[index % slides.length];
  return (
    <div className="style-form">
      <section className="style-form-fields">{children}</section>
      {slide && (
        <aside className="style-gallery" aria-label="Style gallery">
          <div className="style-gallery-frame">
            <img key={slide.image} src={slide.image.startsWith('/style-gallery/')
              ? import.meta.env.BASE_URL + slide.image.slice(1) : slide.image} alt={slide.alt}
              onError={() => setFailedImages(items => [...items, slide.image])} />
          </div>
          <div className="style-gallery-caption">
            <span>{slide.name}</span>
            {slides.length > 1 && <div className="style-gallery-controls">
              {!reducedMotion && <button type="button" aria-label={paused ? 'Play slideshow' : 'Pause slideshow'}
                onClick={() => setPaused(!paused)}>{paused ? '▶' : 'Ⅱ'}</button>}
              <button type="button" aria-label="Next style" onClick={() => {
                setPaused(true);
                setIndex((index + 1) % slides.length);
              }}>→</button>
            </div>}
          </div>
        </aside>
      )}
    </div>
  );
}
