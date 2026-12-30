import { configureTimeZone } from './regional';
import { useEffect, type ReactNode } from 'react';
import { useQuery } from '@tanstack/react-query';

type Platform = {
  timeZone: string; name: string; logo: string; favicon: string; contact: string; registration: boolean;
  uploadKb: number; formats: string[]; categories: string[]; supportEmail: string; supportPhone: string; maintenance: boolean;
  announcement: string; terms: string; privacy: string;
};

export function usePlatform() {
  return useQuery({
    queryKey: ['public-platform'], retry: false, staleTime: 30000, refetchInterval: 60000,
    queryFn: async ({ signal }): Promise<Platform> => {
      const response = await fetch('/api/platform/settings', { signal });
      if (!response.ok) throw new Error('Settings unavailable');
      const platform: Platform = await response.json();
      if (platform.timeZone) configureTimeZone(platform.timeZone);
      return platform;
    },
  }).data;
}

export function PlatformGate({ children }: { children: ReactNode }) {
  const data = usePlatform();
  useEffect(() => {
    function unavailable(event: Event) {
      const image = event.target;
      if (image instanceof HTMLImageElement && image.src.includes('/api/') && !image.src.startsWith('data:')) {
        image.alt = 'Image unavailable';
        image.src = "data:image/svg+xml," + encodeURIComponent(
          '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 160 120"><rect width="160" height="120" fill="#eef2ef"/><path d="M42 86l29-37 19 22 10-9 19 24Z" fill="#8ba399"/></svg>');
      }
    }
    document.addEventListener('error', unavailable, true);
    return () => document.removeEventListener('error', unavailable, true);
  }, []);
  useEffect(() => {
    if (!data?.favicon) return;
    const icon = document.createElement('link');
    icon.rel = 'icon';
    icon.href = 'data:image/png;base64,' + data.favicon;
    document.head.append(icon);
    return () => icon.remove();
  }, [data?.favicon]);
  const contact = [data?.contact, data?.supportEmail, data?.supportPhone].filter(Boolean).join(' · ');
  return <>
    {data?.announcement && <aside className="alert alert-info m-0 text-break">{data.announcement}</aside>}
    {data?.maintenance ? <main className="container py-5"><h1>{data.name} is under maintenance</h1>
      <p>Please try again later.</p></main> : children}
    {(contact || data?.terms || data?.privacy) && <footer className="container py-3 text-break" style={{ whiteSpace: 'pre-wrap' }}>
      {contact}
      {data?.terms && <details><summary>Terms and conditions</summary>{data.terms}</details>}
      {data?.privacy && <details><summary>Privacy policy</summary>{data.privacy}</details>}
    </footer>}
  </>;
}
