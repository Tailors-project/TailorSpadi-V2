import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';
import { usePlatform } from './Platform';

const path = '/auth/profile';
type Details = { firstName: string; lastName: string; email: string; photo?: string };

export function usePersonalProfile(enabled = true) {
  const { api, session } = useAuth();
  return useQuery({
    queryKey: ['personal', session?.user.id], enabled, gcTime: 0, retry: false,
    queryFn: async ({ signal }) => (await api.get<Details>(path, { signal })).data,
  });
}

export function PhotoPicker({ label, select }: { label: string; select: (file?: File) => void }) {
  const settings = usePlatform();
  const [preview, setPreview] = useState('');
  const [error, setError] = useState('');
  const kb = settings?.uploadKb ?? 2048;
  const formats = settings?.formats ?? ['Jpeg', 'Png', 'Webp'];
  const types = formats.map(format => 'image/' + format.toLowerCase());
  useEffect(() => () => { if (preview) URL.revokeObjectURL(preview); }, [preview]);
  return <>
    <label>{label}<input className="form-control" style={{ maxWidth: '100%' }} type="file" accept={types.join(',')}
      onChange={event => {
        const file = event.target.files?.[0];
        const invalid = file && (!types.includes(file.type) || file.size > kb * 1024 || !file.size);
        setError(invalid ? 'Choose a supported image within the size limit.' : '');
        select(invalid ? undefined : file);
        setPreview(file && !invalid ? URL.createObjectURL(file) : '');
      }} /></label>
    <small>{formats.join(', ')} · Up to {kb} KB</small>
    {preview && <img src={preview} alt="Photograph preview" width="96" />}
    {error && <span role="alert">{error}</span>}
  </>;
}

export function PersonalProfile({ customer = false }: { customer?: boolean }) {
  const { api, logout } = useAuth();
  const cache = useQueryClient();
  const [open, setOpen] = useState(false);
  const profile = usePersonalProfile(open);
  const [photo, setPhoto] = useState<File>();
  const [address, setAddress] = useState('');
  const [notice, setNotice] = useState('');
  const save = useMutation({
    onMutate: () => setNotice(''),
    mutationFn: async (operation: () => Promise<unknown>) => { await operation(); },
    onSuccess: async () => {
      await Promise.all(['personal', 'me'].map(key => cache.invalidateQueries({ queryKey: [key] })));
    },
  });
  const user = profile.data;
  return <details className="card p-3 my-3 text-break" onToggle={event => setOpen(event.currentTarget.open)}>
    <summary>{customer ? 'Private photo and sign-in email' : 'Personal profile'}</summary>
    {profile.isLoading && <p>Loading profile…</p>}
    {profile.isError && <p role="alert">{toProblem(profile.error).title}</p>}
    {user && <fieldset disabled={save.isPending} style={{ display: 'grid', gap: '0.75rem', minWidth: 0 }}>
      {!customer && <form className="d-grid gap-2" onSubmit={event => {
        event.preventDefault();
        const data = Object.fromEntries(new FormData(event.currentTarget));
        save.mutate(async () => { await api.put(path, data); setNotice('Name updated across your accounts.'); });
      }}>
        <label>First name<input className="form-control" name="firstName" required maxLength={80} defaultValue={user.firstName} /></label>
        <label>Last name<input className="form-control" name="lastName" required maxLength={80} defaultValue={user.lastName} /></label>
        <button className="btn btn-success">Save name</button>
      </form>}
      {user.photo && <img alt="Personal photograph" width="96" src={'data:image/png;base64,' + user.photo} />}
      <PhotoPicker key={user.photo ? user.photo.slice(-60) : 'empty'} label="Private photograph" select={setPhoto} />
      {photo && <button className="btn btn-success" onClick={() => save.mutate(async () => {
        const body = new FormData();
        body.append('file', photo);
        await api.post(path + '/photo', body, { headers: { 'Content-Type': undefined } });
        setPhoto(undefined);
        setNotice('Photograph saved.');
      })}>Save photograph</button>}
      {user.photo && <button className="btn btn-outline-danger" onClick={() => save.mutate(async () => {
        await api.delete(path + '/photo');
        setPhoto(undefined);
        setNotice('Photograph removed.');
      })}>Remove photograph</button>}
      <p>{user.email}</p>
      <form className="d-grid gap-2" key={address} onSubmit={event => {
        event.preventDefault();
        const data = new FormData(event.currentTarget);
        save.mutate(async () => {
          if (address) {
            await api.post(path + '/email', { email: address, code: data.get('code') });
            await logout();
          } else {
            const email = String(data.get('email')).trim();
            await api.post(path + '/email', { email, password: data.get('password') });
            setAddress(email);
          }
        });
      }}>
        {address ? <>
          <label>8-digit code sent to {address} (valid for 10 minutes)
            <input className="form-control" name="code" required inputMode="numeric" pattern="[0-9]{8}" autoComplete="one-time-code" /></label>
          <button className="btn btn-success">Verify and sign out everywhere</button>
          <button className="btn btn-link" type="button" onClick={() => setAddress('')}>Start over</button>
        </> : <>
          <label>New email<input className="form-control" name="email" required type="email" maxLength={254} /></label>
          <label>Current password<input className="form-control" name="password" type="password" autoComplete="current-password" required /></label>
          <button className="btn btn-outline-success">Send email change code</button>
        </>}
      </form>
      {notice && <span role="status">{notice}</span>}
      {save.isError && <span role="alert">{toProblem(save.error).title}</span>}
    </fieldset>}
  </details>;
}
