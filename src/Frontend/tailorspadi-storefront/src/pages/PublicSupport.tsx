import { useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import { useLocation } from 'react-router-dom';
import { usePlatform, categories, Conversation, toProblem, type Thread } from 'tailorspadi-shared';
import { apiClient } from '../api/client';

export function PublicSupport() {
  const platform = usePlatform();
  const { hash } = useLocation();
  const token = new URLSearchParams(hash.slice(1)).get('token');
  const submit = useMutation({
    mutationFn: (input: FormData) => apiClient.post('/support', Object.fromEntries(input)),
  });
  const [thread, setThread] = useState<Thread>();
  const [draft, setDraft] = useState('');
  const verify = useMutation({
    onSuccess: (result, message) => {
      setThread(result);
      if (message !== undefined) setDraft('');
    },
    onError: error => {
      const problem = toProblem(error);
      if (problem.status === 403 || problem.code === 'support_link') setThread(undefined);
    },
    gcTime: 0,
    mutationFn: async (message?: string) =>
      (await apiClient.post<Thread>('/support/verify', { token, message })).data,
  });
  return <main className="container py-4">
    <section className="support-panel public-help">
      <a href="/">TailorSpadi</a>
      <h1>Help &amp; Support</h1>
      {token ? <>
        {verify.error && <p role="alert">{toProblem(verify.error).title}</p>}
        {!thread ? <>
          <p>Confirm your email to submit your request or open your conversation.</p>
          <button disabled={verify.isPending} onClick={() => verify.mutate(undefined)}>Verify email and continue</button>
        </> : <>
          <Conversation thread={thread} />
          {thread.status !== 'Closed' && <form onSubmit={event => {
            event.preventDefault();
            verify.mutate(draft);
          }}>
            <label>Reply<textarea disabled={verify.isPending} value={draft} onChange={event => setDraft(event.target.value)} name="message" required maxLength={4000} /></label>
            <button disabled={verify.isPending}>Send reply</button>
          </form>}
        </>}
      </> : submit.isSuccess ? <p role="status">Check your email for a verification link. Verify within 24 hours to send your request.</p> :
        <form onSubmit={event => {
          event.preventDefault();
          submit.mutate(new FormData(event.currentTarget));
        }}>
          <p>You can request help without signing in. Never send a password or verification code.</p>
          <label>Full name<input name="name" required autoComplete="name" maxLength={100} /></label>
          <label>Email address<input name="email" required type="email" autoComplete="email" maxLength={254} /></label>
          <label>Business name or shop address (optional)<input name="business" maxLength={180} /></label>
          <label>Category<select name="category">{(platform?.categories ?? categories).map(category => <option key={category}>{category}</option>)}</select></label>
          <label>Description<textarea name="description" required maxLength={4000} /></label>
          {submit.error && <p role="alert">{toProblem(submit.error).title}</p>}
          <button disabled={submit.isPending}>Send verification email</button>
        </form>}
    </section>
  </main>;
}
