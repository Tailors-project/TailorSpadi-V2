import { defaultTimeZone } from 'tailorspadi-shared';
import { useState, type FormEvent } from 'react';
import { useQuery } from '@tanstack/react-query';
import { toProblem, useAuth } from 'tailorspadi-shared';

const fields = {
  name: 'Platform name', contact: 'Contact details', timeZone: 'Time zone',
  supportEmail: 'Support email', supportPhone: 'Support phone',
  uploadKb: 'Maximum upload (1–2048 KB)', quality: 'Image quality (40–100)',
};
const paragraphs = { announcement: 'Public announcement', paymentInstructions: 'Manual transfer instructions',
  terms: 'Terms and conditions', privacy: 'Privacy policy' };
const switches = { registration: 'Allow business registration', emailReminders: 'Send subscription reminder emails',
  maintenance: 'Maintenance mode (blocks public and shop access)' };
type Settings = Record<keyof typeof fields | keyof typeof paragraphs | 'country' | 'currency' | 'logo' | 'favicon', string> &
  Record<keyof typeof switches, boolean> & { categories: string[]; formats: string[] };
type Overview = { revision: number; settings: Settings; eligible: number; activatedAtUtc?: string;
  priced: string[]; bank?: { name: string; bank: string; number: string } };

async function image(form: FormData, key: string, previous: string) {
  if (form.has('remove-' + key)) return '';
  const file = form.get(key) as File;
  if (!file.size) return previous;
  if (file.size > 2097152) throw new Error('Choose an image under 2 MB.');
  return new Promise<string>((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result).split(',')[1]);
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(file);
  });
}

export function PlatformSettings() {
  const { api } = useAuth();
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);
  const path = '/admin/settings';
  const storage = useQuery({
    queryKey: [path, 'storage'], refetchInterval: 60000,
    queryFn: async () => (await api.get<{ issues: { businessName: string; missingImages: string[] }[]; lastCheck?: string }>(path + '/storage')).data,
  });
  const { data, error, refetch } = useQuery({
    queryKey: [path], gcTime: 0, retry: false, refetchOnWindowFocus: false,
    queryFn: async () => (await api.get<Overview>(path)).data,
  });
  if (error) return <p role="alert">{toProblem(error).title}</p>;
  if (!data) return <p>Loading settings…</p>;
  const { settings, revision, priced, bank } = data;

  async function submit(event: FormEvent<HTMLFormElement>, launch: boolean) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setBusy(true);
    setMessage('');
    try {
      if (launch) {
        await api.post(path + '/activate', { revision, confirm: true });
      } else {
        const update = {
          ...settings,
          ...Object.fromEntries([...Object.keys(fields), ...Object.keys(paragraphs)].map(key => [key, form.get(key)])),
          ...Object.fromEntries(Object.keys(switches).map(key => [key, form.has(key)])),
          uploadKb: Number(form.get('uploadKb')), quality: Number(form.get('quality')),
          categories: String(form.get('categories')).split('\n').map(c => c.trim()).filter(Boolean),
          formats: form.getAll('formats'), logo: await image(form, 'logo', settings.logo),
          favicon: await image(form, 'favicon', settings.favicon),
        };
        if (form.get('timeZone') !== settings.timeZone && !window.confirm(
          'Change the time zone for all businesses? Monthly resets and displayed times will follow the new zone.'
        )) return;
        await api.put(path, { revision, confirm: true, settings: update });
      }
      await refetch();
      setMessage(launch ? 'Commercial plans activated.' : 'Settings saved.');
    } catch (e) { setMessage(toProblem(e).title); }
    finally { setBusy(false); }
  }

  return <section className="text-break">
    <h2>Platform settings</h2>
    <section className="card p-3 mb-3">
      <h3>Business storage</h3>
      <p>Files are verified daily. Unavailable files keep their last known size.</p>
      {storage.isError && <p role="alert">Storage status unavailable.</p>}
      {storage.data?.issues.map(issue => <details key={issue.missingImages[0]} className="alert alert-warning">
        <summary>{issue.businessName} · {issue.missingImages.length} unavailable</summary>
        {issue.missingImages.map(id => <div key={id}>{id}</div>)}
      </details>)}
      <button className="btn btn-outline-primary" disabled={busy} onClick={async () => {
        setBusy(true);
        try {
          await api.post(path + '/storage');
          await storage.refetch();
          setMessage('Storage verification finished.');
        } catch (error) {
          setMessage(toProblem(error).title);
        } finally {
          setBusy(false);
        }
      }}>Verify storage and retry missing files</button>
    </section>
    <p>Supported market · {settings.country} ({settings.currency})</p>
    <form key={revision} onSubmit={e => submit(e, false)}>
      <div className="admin-fields">
        {Object.entries(fields).map(([key, label]) => <label key={key}>{label}
          <input name={key} className="form-control" defaultValue={settings[key as keyof typeof fields]}
            type={['uploadKb', 'quality'].includes(key) ? 'number' : key === 'supportEmail' ? 'email' : 'text'} /></label>)}
        {(['logo', 'favicon'] as const).map(key => <div key={key}>
          <label>Platform {key}<input type="file" className="form-control" name={key} accept="image/png,image/webp,image/jpeg" /></label>
          {settings[key] && <label><input name={'remove-' + key} type="checkbox" /> Remove {key}</label>}
        </div>)}
        <label>Support categories (one per line)<textarea className="form-control" name="categories" rows={6}
          defaultValue={settings.categories.join('\n')} required /></label>
        {Object.entries(paragraphs).map(([key, label]) => <label className="w-100" key={key}>{label}
          <textarea className="form-control" name={key} defaultValue={settings[key as keyof typeof paragraphs]} /></label>)}
      </div>
      <fieldset><legend>Allowed image formats</legend>
        {['Png', 'Jpeg', 'Webp'].map(format => <label className="me-3" key={format}>
          <input name="formats" type="checkbox" value={format} defaultChecked={settings.formats.includes(format)} /> {format}</label>)}
      </fieldset>
      {Object.entries(switches).map(([key, label]) => <label className="d-block my-2" key={key}>
        <input type="checkbox" name={key} defaultChecked={settings[key as keyof typeof switches]} /> {label}</label>)}
      <label className="d-block my-3"><input type="checkbox" required /> I have reviewed these settings</label>
      <button disabled={busy} className="btn btn-primary">Save platform settings</button>
    </form>
    {message && <p role="status">{message}</p>}
    <h3 className="mt-4">Commercial activation</h3>
    {data.activatedAtUtc ? <p>Active since {new Date(data.activatedAtUtc).toLocaleString('en-GB', { timeZone: defaultTimeZone })}</p> :
      <form onSubmit={e => submit(e, true)}>
        <p>Priced plans · {priced.join(', ') || 'None'}</p>
        <p>{bank ? [bank.bank, bank.name, bank.number].join(' · ') : 'Set an active primary bank account first.'}</p>
        <p>{data.eligible} existing businesses qualify for 30 days of Professional. Other shops start on Free with staff suspended. Trials remain available.</p>
        <label className="d-block my-3"><input type="checkbox" required /> I verified the prices and account and understand activation is permanent</label>
        <button className="btn btn-danger" disabled={busy || !bank || !priced.length}>Activate commercial plans</button>
      </form>}
  </section>;
}
