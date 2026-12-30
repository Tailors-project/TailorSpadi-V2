import { useCallback, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth, type ManagedStyle } from 'tailorspadi-shared';
import { GarmentFields, MeasurementFields, PhotoFields, type UploadState } from './StyleFields';
import { problemText, reviewChanges, shopHref, statusNames, stylesPath, useCategories } from './catalog';
import { StylePreview } from './StylePreview';
import { useStyleDraft } from './useStyleDraft';
import { useUnsavedChanges } from './useUnsavedChanges';

type Panel = 'edit' | 'preview' | 'publish' | 'discard' | 'unpublish' | 'delete';

function Editor({ initial }: { initial: ManagedStyle }) {
  const client = useQueryClient();
  const navigate = useNavigate();
  const { api } = useAuth();
  const categories = useCategories();
  const [panel, setPanel] = useState<Panel>('edit');
  const [uploadState, setUploadState] = useState<UploadState>('idle');
  const photosPending = uploadState !== 'idle';
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [position, setPosition] = useState(initial.featuredOrder?.toString() ?? '');
  const onSaved = useCallback(
    (record: ManagedStyle) => {
      client.setQueryData(['backoffice', 'style', record.id], record);
      void client.invalidateQueries({ queryKey: ['backoffice', 'styles'] });
    },
    [client],
  );
  const draft = useStyleDraft(initial, onSaved);
  const { style, details } = draft;
  const releaseGuard = useUnsavedChanges(photosPending || draft.saveState !== 'saved' || position !== (style.featuredOrder?.toString() ?? ''));
  const fields = { value: details, edit: draft.edit };
  async function run(operation: () => Promise<void>) {
    setBusy(true);
    setError('');
    try {
      await operation();
    } catch (caught) {
      setError(problemText(caught));
    } finally {
      setBusy(false);
    }
  }
  async function confirm() {
    if (panel === 'delete') {
      await draft.remove();
      releaseGuard();
      await client.invalidateQueries({ queryKey: ['backoffice', 'styles'] });
      navigate('/backoffice/styles');
    } else if (panel === 'publish' || panel === 'discard' || panel === 'unpublish') {
      await draft.action(panel);
      setPanel('edit');
    }
  }
  const changes = panel === 'publish' ? reviewChanges(style, categories.data ?? []) : [];
  const styleName = details.name || 'Untitled style';
  const actionTitle =
    panel === 'publish'
      ? style.live
        ? 'Review changes to ' + styleName
        : 'Publish ' + styleName + '?'
      : panel === 'discard'
        ? 'Discard unpublished changes to ' + styleName + '?'
        : panel === 'unpublish'
          ? 'Unpublish ' + styleName + '?'
          : 'Delete ' + styleName + '?';
  const confirmation = panel !== 'edit' && panel !== 'preview';
  return (
    <>
      <Link className="page-action page-back" to="/backoffice/styles">Back to catalog</Link>
      <header className="studio-heading">
        <div>
          <h1>{styleName}</h1>
          <span className={'studio-status status-' + style.status}>{statusNames[style.status]}</span>
        </div>
        <span className="studio-save-state" role="status">
          {uploadState === 'uploading' || draft.saveState === 'saving'
            ? 'Saving…'
            : uploadState === 'failed' || draft.saveState === 'error'
              ? 'Changes not saved'
              : 'Saved'}
        </span>
      </header>
      {(error || draft.error) && (
        <div className="studio-error" role="alert">
          {error || draft.error}
          {draft.saveState === 'error' &&
            (draft.conflict ? (
              <button
                disabled={busy}
                onClick={() =>
                  void run(async () => {
                    const { data } = await api.get<ManagedStyle>(stylesPath + '/' + style.id);
                    draft.replace(data);
                  })
                }
              >
                Reload saved draft
              </button>
            ) : (
              <button disabled={busy} onClick={() => void run(draft.save)}>
                Retry
              </button>
            ))}
        </div>
      )}
      {!confirmation && (
        <div className="studio-toolbar">
          <div className="studio-switch" aria-label="Style editor mode">
            <button
              disabled={busy || photosPending}
              aria-pressed={panel === 'edit'}
              onClick={() => setPanel('edit')}
            >
              Edit style
            </button>
            <button
              disabled={busy || photosPending}
              aria-pressed={panel === 'preview'}
              onClick={() => setPanel('preview')}
            >
              Preview
            </button>
          </div>
          <div className="studio-actions">
            <button disabled={busy || photosPending} onClick={() => void run(draft.save)}>
              Save draft
            </button>
            <button
              className="studio-primary"
              disabled={busy || photosPending || (style.status === 'published' && draft.saveState === 'saved')}
              onClick={() =>
                void run(async () => {
                  // Older drafts can contain an unfinished group that would block publication.
                  if (details.options.some(group => group.values.length === 0)) {
                    draft.edit(current => ({ ...current, options: current.options.filter(group => group.values.length > 0) }));
                  }
                  await draft.save();
                  setPanel('publish');
                })
              }
            >
              {style.live ? 'Publish changes' : 'Publish'}
            </button>
          </div>
        </div>
      )}
      {panel === 'preview' && <StylePreview value={details} styleId={style.id} />}
      {panel === 'edit' && (
        <fieldset className="studio-editor" disabled={busy}>
          <div>
            <GarmentFields {...fields} categories={categories.data ?? []} />
            {categories.isError && (
              <p role="alert">
                Categories could not be loaded.{' '}
                <button onClick={() => void categories.refetch()}>Retry categories</button>
              </p>
            )}
            <PhotoFields {...fields} photoLimit={style.photoLimit} styleId={style.id} onUploadState={setUploadState} />
            <MeasurementFields {...fields} />
          </div>
          <aside>
            <section className="studio-panel">
              <h2>Homepage placement</h2>
              <p className="studio-hint">Featured styles appear in position order, lowest first.</p>
              <label>
                Featured position
                <input
                  type="number"
                  min="0"
                  step="1"
                  placeholder="Not featured"
                  value={position}
                  onChange={(e) => setPosition(e.target.value)}
                />
              </label>
              <button
                disabled={
                  photosPending ||
                  position === (style.featuredOrder?.toString() ?? '') ||
                  (position !== '' && (!Number.isInteger(Number(position)) || Number(position) < 0))
                }
                onClick={() =>
                  void run(() =>
                    draft.action('featured', { featuredOrder: position === '' ? null : Number(position) }),
                  )
                }
              >
                Save placement
              </button>
              {style.featuredOrder !== null && (
                <button
                  disabled={photosPending}
                  onClick={() =>
                    void run(async () => {
                      await draft.action('featured', { featuredOrder: null });
                      setPosition('');
                    })
                  }
                >
                  Remove from featured
                </button>
              )}
            </section>
            <section className="studio-panel studio-management">
              <h2>Manage style</h2>
              {style.live && style.slug && (
                <a className="page-action" href={shopHref('/styles/' + encodeURIComponent(style.slug))}>View published style</a>
              )}
              {style.live && (style.status === 'pending' || draft.saveState !== 'saved') && (
                <button disabled={photosPending} onClick={() => setPanel('discard')}>
                  Discard unpublished edits
                </button>
              )}
              {style.live && (
                <button disabled={photosPending} onClick={() => setPanel('unpublish')}>
                  Unpublish style
                </button>
              )}
              <button disabled={photosPending} onClick={() => setPanel('delete')}>
                Delete style
              </button>
            </section>
          </aside>
        </fieldset>
      )}
      {confirmation && (
        <section className="studio-panel studio-review" aria-label="Confirm catalog action">
          <h2>{actionTitle}</h2>
          {panel === 'publish' && style.live && (
            <ul className="studio-changes">
              {changes.map((change, index) => (
                <li key={index}>
                  <strong>{change.field}</strong>
                  <span>
                    {change.before} → {change.after}
                  </span>
                </li>
              ))}
            </ul>
          )}
          {panel === 'publish' && !style.live && (
            <p>Customers will be able to open this style from your storefront.</p>
          )}
          {panel === 'discard' && <p>The editor will return to the currently published style.</p>}
          {panel === 'unpublish' && <p>This style will be removed from your public catalog.</p>}
          {panel === 'delete' && <p>Deleting this style is permanent.</p>}
          <div className="studio-actions">
            <button
              disabled={busy}
              onClick={() => {
                setPanel('edit');
                setError('');
              }}
            >
              Return to editing
            </button>
            <button className="studio-primary" disabled={busy} onClick={() => void run(confirm)}>
              {panel === 'publish'
                ? style.live
                  ? 'Publish changes'
                  : 'Publish style'
                : panel === 'discard'
                  ? 'Discard edits'
                  : panel === 'unpublish'
                    ? 'Unpublish'
                    : 'Delete permanently'}
            </button>
          </div>
        </section>
      )}
    </>
  );
}

export function StyleEditor() {
  const { id } = useParams();
  const { api } = useAuth();
  const style = useQuery({
    queryKey: ['backoffice', 'style', id],
    queryFn: async ({ signal }) => (await api.get<ManagedStyle>(stylesPath + '/' + id, { signal })).data,
    staleTime: 0,
  });
  if (style.isError)
    return (
      <p role="alert">
        {problemText(style.error)} <button onClick={() => void style.refetch()}>Retry</button>
      </p>
    );
  if (!style.data) return <p role="status">Loading style…</p>;
  return <Editor key={id} initial={style.data} />;
}
