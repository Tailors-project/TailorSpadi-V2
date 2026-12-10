import { useCallback, useEffect, useRef, useState } from 'react';
import { toProblem, useAuth, type ManagedStyle, type StyleDetails } from 'tailorspadi-shared';
import { problemText, stylesPath } from './catalog';

export function useStyleDraft(initial: ManagedStyle, onSaved: (style: ManagedStyle) => void) {
  const { api } = useAuth();
  const [style, setStyle] = useState(initial);
  const [details, setDetails] = useState(initial.draft);
  const [saveState, setSaveState] = useState<'saved' | 'saving' | 'error'>('saved');
  const [error, setError] = useState('');
  const [conflict, setConflict] = useState(false);
  const current = useRef(initial);
  const draft = useRef(initial.draft);
  const dirty = useRef(false);
  const activeSave = useRef<Promise<void> | null>(null);
  const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const base = `${stylesPath}/${initial.id}`;

  // Reopening a cached style can render before its fresh revision arrives.
  // Adopt that revision only while the editor has no outstanding local work.
  useEffect(() => {
    if (initial.version <= current.current.version || dirty.current || activeSave.current) return;
    current.current = initial;
    draft.current = initial.draft;
    setStyle(initial);
    setDetails(initial.draft);
  }, [initial]);

  const receive = useCallback(
    (record: ManagedStyle) => {
      current.current = record;
      setStyle(record);
      onSaved(record);
    },
    [onSaved],
  );

  const save = useCallback((): Promise<void> => {
    clearTimeout(timer.current);
    if (activeSave.current) return activeSave.current;
    if (!dirty.current) return Promise.resolve();
    const persist = async () => {
      setError('');
      setSaveState('saving');
      try {
        // Edits made during a PUT are written next with the version returned by that PUT.
        while (dirty.current) {
          const snapshot = draft.current;
          const result = await api.put<ManagedStyle>(base, {
            version: current.current.version,
            details: snapshot,
          });
          receive(result.data);
          dirty.current = draft.current !== snapshot;
          // Keep the input text under the cursor. A server-trimmed trailing space
          // must not disappear between two words while the tailor is typing.
        }
        setSaveState('saved');
      } catch (caught) {
        setSaveState('error');
        setConflict(toProblem(caught).status === 409);
        setError(problemText(caught));
        throw caught;
      } finally {
        activeSave.current = null;
      }
    };
    activeSave.current = persist();
    return activeSave.current;
  }, [api, base, receive]);

  function edit(update: (previous: StyleDetails) => StyleDetails) {
    draft.current = update(draft.current);
    dirty.current = true;
    setDetails(draft.current);
    setSaveState('saving');
    clearTimeout(timer.current);
    timer.current = setTimeout(() => void save().catch(() => {}), 800);
  }

  async function action(kind: 'publish' | 'discard' | 'unpublish' | 'featured', extra = {}) {
    clearTimeout(timer.current);
    if (kind === 'discard') {
      // Wait for an already-sent save so it cannot resurrect discarded edits.
      if (activeSave.current) await activeSave.current;
    } else {
      await save();
    }
    const result = await api[kind === 'featured' ? 'put' : 'post']<ManagedStyle>(base + '/' + kind, {
      version: current.current.version,
      ...extra,
    });
    replace(result.data);
  }

  async function remove() {
    clearTimeout(timer.current);
    // Deleting also works when the unsaved draft has validation errors.
    if (activeSave.current) await activeSave.current.catch(() => {});
    await api.delete(base, { params: { version: current.current.version } });
    dirty.current = false;
  }

  function replace(record: ManagedStyle) {
    clearTimeout(timer.current);
    dirty.current = false;
    draft.current = record.draft;
    setDetails(record.draft);
    receive(record);
    setConflict(false);
    setError('');
    setSaveState('saved');
  }

  useEffect(() => {
    const warn = (event: BeforeUnloadEvent) => {
      if (dirty.current) event.preventDefault();
    };
    window.addEventListener('beforeunload', warn);
    return () => {
      window.removeEventListener('beforeunload', warn);
      clearTimeout(timer.current);
      if (dirty.current) void save().catch(() => {});
    };
  }, [save]);

  return { style, details, saveState, error, conflict, edit, save, action, remove, replace };
}
