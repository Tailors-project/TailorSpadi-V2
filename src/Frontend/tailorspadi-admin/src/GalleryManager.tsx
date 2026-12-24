import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { toProblem, useAuth } from 'tailorspadi-shared';

interface Slide { id: string; name: string; alt: string; position: number; image: string }

export function GalleryManager() {
  const { api } = useAuth();
  const opener = useRef<HTMLButtonElement>(null);
  const gallery = useQuery({
    queryKey: ['platform-gallery'],
    queryFn: async () => (await api.get<Slide[]>('/style-gallery')).data,
  });
  const [editing, setEditing] = useState<Slide | null>(null);
  const [file, setFile] = useState<File | null>(null);
  const [preview, setPreview] = useState('');
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [revision, setRevision] = useState(0);
  const dirty = useRef(false);
  useEffect(() => {
    if (!editing && !busy && opener.current) {
      opener.current.focus();
      opener.current = null;
    }
  }, [editing, busy]);
  useEffect(() => {
    if (!file) { setPreview(''); return; }
    const url = URL.createObjectURL(file);
    setPreview(url);
    return () => URL.revokeObjectURL(url);
  }, [file]);

  function select(slide: Slide | null) {
    dirty.current = false;
    setError('');
    setMessage('');
    setEditing(slide);
    setFile(null);
    setRevision(n => n + 1);
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    setBusy(true);
    setMessage('');
    setError('');
    try {
      if (editing) {
        await api.put('/admin/style-gallery/' + editing.id, {
          name: data.get('name'), alt: data.get('alt'), position: Number(data.get('position')),
        });
      } else {
        await api.post('/admin/style-gallery', data);
      }
      await gallery.refetch();
      select(null);
      setMessage(editing ? 'Gallery updated.' : 'Style uploaded and published.');
    } catch (caught) { setError(toProblem(caught).title); }
    finally { setBusy(false); }
  }

  async function remove(slide: Slide) {
    if (!window.confirm('Remove ' + slide.name + ' from all form galleries?')) return;
    setBusy(true);
    setError('');
    setMessage('');
    try {
      await api.delete('/admin/style-gallery/' + slide.id);
      if (editing?.id === slide.id) select(null);
      setMessage('Style removed.');
      await gallery.refetch();
    } catch (caught) { setError(toProblem(caught).title); }
    finally { setBusy(false); }
  }

  return <section className="placeholder-card p-4">
    <Link className="page-action page-back" to="/admin">Administration</Link>
    <h1 className="mt-3">Style gallery</h1>
    <p>Photos appear on account and onboarding forms across all shops as soon as you upload them.</p>
    {busy && <p role="status">Updating gallery...</p>}
    {message && <p className="alert alert-success" role="status">{message}</p>}
    {error && <p className="alert alert-danger" role="alert">{error}</p>}
    <div className="row g-4">
      <div className="col-lg-6">
        <h2 className="h4">{editing ? 'Edit style' : 'Upload a style'}</h2>
        <form key={revision} onSubmit={save} onChange={() => { dirty.current = true; setMessage(''); }}>
          <fieldset disabled={busy}>
            {!editing && <label className="form-label w-100">Outfit photo (up to 2 MB)
              <input className="form-control" type="file" name="file" accept="image/png,image/jpeg,image/webp" required
                onChange={e => setFile(e.target.files?.[0] ?? null)} /></label>}
            {(preview || editing) && <img className="gallery-preview" alt="Selected outfit" src={preview || editing?.image} />}
            <label className="form-label w-100">Style name<input className="form-control" name="name" autoFocus={!!editing} required maxLength={100} defaultValue={editing?.name} /></label>
            <label className="form-label w-100">Photo description<textarea className="form-control" name="alt" required maxLength={300} defaultValue={editing?.alt} /></label>
            <label className="form-label w-100">Display position<input className="form-control" name="position" type="number" min={1} max={2147483647}
              required defaultValue={editing?.position ?? ((gallery.data?.at(-1)?.position ?? 0) + 1)} /></label>
            <button className="btn btn-success" disabled={gallery.isPending}>{editing ? 'Save changes' : 'Upload and publish'}</button>
            {editing && <button type="button" className="btn btn-link" onClick={() => select(null)}>Cancel</button>}
          </fieldset>
        </form>
      </div>
      <div className="col-lg-6">
        <h2 className="h4">Published styles</h2>
        {gallery.isPending && <p role="status">Loading styles…</p>}
        {gallery.isError && <p className="alert alert-danger" role="alert">Gallery could not load. <button className="btn btn-outline-danger" disabled={gallery.isFetching} onClick={() => void gallery.refetch()}>{gallery.isFetching ? 'Retrying...' : 'Retry'}</button></p>}
        {gallery.isSuccess && gallery.data.length === 0 && <p className="admin-empty" role="status">No published styles yet. Upload an outfit to replace the sample photos on account forms.</p>}
        <ul className="list-unstyled">{gallery.data?.map(slide => <li key={slide.id} className="gallery-row">
          <img src={slide.image} alt={slide.alt} />
          <div><strong>{slide.name}</strong><div>Position {slide.position}</div>
            <button disabled={busy || editing?.id === slide.id} className="btn btn-link p-0 me-3" aria-label={'Edit ' + slide.name} onClick={event => {
              if (dirty.current && !window.confirm('Discard unsaved changes and edit ' + slide.name + '?')) return;
              opener.current = event.currentTarget;
              select(slide);
            }}>Edit</button>
            <button disabled={busy} className="btn btn-link gallery-remove p-0" aria-label={'Remove ' + slide.name} onClick={() => void remove(slide)}>Remove</button>
          </div>
        </li>)}</ul>
      </div>
    </div>
  </section>;
}
