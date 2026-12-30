import { useEffect, type ReactNode } from 'react';
import { useQuery } from '@tanstack/react-query';

type Platform = {
  name: string; logo: string; favicon: string; contact: string; registration: boolean;
  uploadKb: number; formats: string[]; categories: string[]; supportEmail: string; supportPhone: string; maintenance: boolean;
  announcement: string; terms: string; privacy: string;
};

export function usePlatform() {
  return useQuery({
    queryKey: ['public-platform'], retry: false, staleTime: 30000, refetchInterval: 60000,
    queryFn: async ({ signal }): Promise<Platform> => {
      const response = await fetch('/api/platform/settings', { signal });
      if (!response.ok) throw new Error('Settings unavailable');
      return response.json();
    },
  }).data;
}

export function PlatformGate({ children }: { children: ReactNode }) {
  const data = usePlatform();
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
