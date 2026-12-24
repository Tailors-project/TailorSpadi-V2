import { useEffect, useRef } from 'react';
import { useBlocker } from 'react-router-dom';

export function useUnsavedChanges(unsaved: boolean) {
  const released = useRef(false);
  const blocker = useBlocker(({ nextLocation }) =>
    unsaved && !released.current && /^\/backoffice(?:\/|$)/.test(nextLocation.pathname),
  );

  useEffect(() => {
    if (blocker.state !== 'blocked') return;
    if (window.confirm('Your changes may not be saved. Leave this page?')) blocker.proceed();
    else blocker.reset();
  }, [blocker]);

  useEffect(() => {
    if (!unsaved) return;
    function warn(event: BeforeUnloadEvent) {
      if (released.current) return;
      event.preventDefault();
      event.returnValue = true;
    }
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [unsaved]);

  return () => { released.current = true; };
}
