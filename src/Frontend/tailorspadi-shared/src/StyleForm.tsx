import { useEffect, useState, type ReactNode } from 'react';
import './StyleForm.css';

interface StyleSlide {
  name: string;
  image: string;
  alt: string;
}

const safeImage = /^\/(?:api\/style-gallery\/[a-f0-9-]{36}\/image|style-gallery\/[\w-]+\.webp)$/i;

function isSlide(value: unknown): value is StyleSlide {
  if (!value || typeof value !== 'object') return false;
  const slide = value as Partial<StyleSlide>;
  return typeof slide.name === 'string' && Boolean(slide.name.trim()) &&
    typeof slide.alt === 'string' && typeof slide.image === 'string' &&
    safeImage.test(slide.image);
}

export function StyleForm({ children }: { children: ReactNode }) {
  const [slides, setSlides] = useState<StyleSlide[]>([]);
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
        if (Array.isArray(data) && !controller.signal.aborted) setSlides(data.filter(isSlide));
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
            <img key={slide.image} src={slide.image} alt={slide.alt}
              onError={() => setSlides(items => items.filter(item => item.image !== slide.image))} />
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
