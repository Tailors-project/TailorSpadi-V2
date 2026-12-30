import { defaultTimeZone } from './regional';
import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from './AuthProvider';
import { toProblem } from './http';
import { usePlatform } from './Platform';
import { GrantPanel } from './SupportAccess';
import './support.css';

export const categories = ['Account and login', 'Orders and production', 'Subscription and billing', 'Technical issues', 'Feature suggestions', 'Other'];
const statuses = ['Open', 'In Progress', 'Awaiting Response', 'Resolved', 'Closed'];
type Ticket = { id: string; tenantId?: string; reference: string; business: string; category: string; subject: string; status: string; awaitingSupport: boolean };
export type Thread = Ticket & { revision: string; email: string; contact: string; screenshots: string[];
  messages: { sender: string; text: string; atUtc: string }[] };

export function Conversation({ thread }: { thread: Thread }) {
  return <>
    <h3>{thread.subject}</h3>
    <p>{thread.reference} · {thread.category} · {thread.status}</p>
    <p>{thread.contact} · {thread.email} {thread.business}</p>
    {thread.messages.map((message, index) => <article key={index}>
      <strong>{message.sender}</strong> <small>{new Date(message.atUtc).toLocaleString('en-GB', { timeZone: defaultTimeZone })}</small>
      <p className="support-message">{message.text}</p>
    </article>)}
    {thread.screenshots.map((image, index) =>
      <img key={index} alt={'Screenshot ' + (index + 1)} src={'data:image/webp;base64,' + image} />)}
  </>;
}

async function screenshot(file: File, formats: string[]) {
  const image = await createImageBitmap(file);
  const scale = Math.min(1, 1600 / Math.max(image.width, image.height));
  const canvas = document.createElement('canvas');
  canvas.width = image.width * scale;
  canvas.height = image.height * scale;
  canvas.getContext('2d')!.drawImage(image, 0, 0, canvas.width, canvas.height);
  image.close();
  return canvas.toDataURL(formats.includes('Jpeg') ? 'image/jpeg' : formats.includes('Webp') ? 'image/webp' : 'image/png', 0.8).split(',')[1];
}

export function Support({ admin = false, shop, appeal = false }: { appeal?: boolean; admin?: boolean; shop?: string }) {
  const { api, session } = useAuth();
  const client = useQueryClient();
  const platform = usePlatform();
  const [params] = useSearchParams();
  const subject = !admin && !appeal ? params.get('subject')?.slice(0, 120) : undefined;
  const base = appeal ? '/account/appeals' : admin ? '/admin/support' : '/backoffice/support';
  const scope = [base, session?.user.id, shop];
  const [selected, setSelected] = useState('');
  const [notice, setNotice] = useState('');
  const list = useQuery({
    queryKey: [...scope, 'requests'], gcTime: 0, staleTime: 0, refetchInterval: 20000, retry: false,
    queryFn: async ({ signal }) => (await api.get<Ticket[]>(base, { params: { shop }, signal })).data,
  });
  const detail = useQuery({
    queryKey: [...scope, 'thread', selected], enabled: !!selected, gcTime: 0, staleTime: 0, retry: false, refetchInterval: 20000,
    queryFn: async ({ signal }) => (await api.get<Thread>(base + '/' + selected, { signal })).data,
  });
  const send = useMutation({
    mutationFn: async (form: HTMLFormElement) => {
      const values = new FormData(form);
      const files = values.getAll('screenshots').filter((entry): entry is File => entry instanceof File && !!entry.size);
      if (files.length > 3 || files.some(file => file.size > 5000000)) throw new Error('Choose up to three images, each under 5 MB.');
      const screenshots = await Promise.all(files.map(file => screenshot(file, platform?.formats ?? ['Jpeg'])));
      if (screenshots.join('').length > 860000) throw new Error('Please crop your screenshots or attach fewer images.');
      const input = selected ? { revision: detail.data?.revision, message: values.get('message'), status: values.get('status') } :
        { subject: values.get('subject'), category: values.get('category'), description: values.get('description'), screenshots };
      return (await api.post<{ id?: string; deliveryFailed?: boolean }>(selected ? base + '/' + selected : base, input)).data;
    },
    onMutate: () => setNotice(''),
    onSuccess: async (result, form) => {
      form.reset();
      if (result.id) setSelected(result.id);
      setNotice(result.deliveryFailed ? 'Saved. Email delivery failed. Send another update to retry.' : result.id ? 'Request submitted.' : 'Update saved.');
      await client.invalidateQueries({ queryKey: scope });
      if (admin) await client.invalidateQueries({ queryKey: ['admin-overview'] });
    },
  });
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    send.mutate(event.currentTarget);
  }
  function select(id: string) {
    setSelected(id);
    setNotice('');
    send.reset();
  }
  const denied = [list.error, detail.error].find(error => error && [401, 403].includes(toProblem(error).status));
  if (denied) return <p role="alert">{toProblem(denied).title}</p>;
  const error = list.error ?? detail.error;
  return <section className="support-panel">
    <h2>{admin ? 'Support requests' : 'Help & Support'}</h2>
    {error && <p role="alert">{toProblem(error).title}</p>}
    {notice && <p role="status">{notice}</p>}
    {send.error && <p role="alert">{send.error.name === 'Error' ? send.error.message : toProblem(send.error).title}</p>}
    {selected ? <>
      <button type="button" disabled={send.isPending} onClick={() => select('')}>Back to requests</button>
      {!detail.data ? <p>Loading conversation…</p> : <>
        <Conversation thread={detail.data} />
        {(admin || detail.data.status !== 'Closed') && <form key={selected} onSubmit={submit}>
          {admin && <label>Request status<select name="status" key={detail.data.status} defaultValue={detail.data.status}>
            {statuses.map(status => <option key={status}>{status}</option>)}</select></label>}
          <label>Reply<textarea readOnly={send.isPending} name="message" required={!admin} maxLength={4000} /></label>
          {admin && !detail.data.tenantId && <small>For public requests, send an update without changes to email a fresh conversation link.</small>}
          <button disabled={send.isPending}>{admin ? 'Send update' : 'Send reply'}</button>
        </form>}
      </>}
    </> : <>
      {!admin && <details open={!!subject}>
        <summary>{appeal ? 'Submit appeal or get help' : 'New support request'}</summary>
        <p>Only share details needed to investigate. A request does not grant access to business records.</p>
        <form onSubmit={submit}>
          <label>Subject<input name="subject" defaultValue={subject} required maxLength={120} /></label>
          <label>Category<select name="category">{(platform?.categories ?? categories).map(value => <option key={value}>{value}</option>)}</select></label>
          <label>Description<textarea name="description" required maxLength={4000} /></label>
          <label>Screenshots (optional, up to 3)<input name="screenshots" type="file" accept="image/png,image/jpeg,image/webp" multiple /></label>
          <button disabled={send.isPending}>Submit request</button>
        </form>
      </details>}
      {!list.data ? <p>Loading requests…</p> : !list.data.length && <p>No requests yet.</p>}
      {list.data?.map(ticket => <article key={ticket.id}>
        <button type="button" disabled={send.isPending} onClick={() => select(ticket.id)}>{ticket.reference} · {ticket.subject}</button>
        <p>{ticket.status}{admin && ticket.awaitingSupport && ' · Needs a reply'} · {ticket.business || 'Public request'}</p>
        {admin && !shop && ticket.tenantId &&
          <Link to={'/admin/businesses/' + ticket.tenantId + '?tab=Support'}>Open business support</Link>}
      </article>)}
    </>}
    {!appeal && (!admin || shop) && <GrantPanel admin={admin} shop={shop} base={base} />}
  </section>;
}
