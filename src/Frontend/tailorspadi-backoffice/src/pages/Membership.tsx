import { defaultTimeZone } from 'tailorspadi-shared';
import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { PhotoPicker, usePersonalProfile, toProblem, useAuth } from 'tailorspadi-shared';
import { formatBusinessTime } from '../time';
import { ProfileFields, type Profile } from './StaffProfile';

type Review = { business: string; employmentType: string; roles: string[]; message: string; expiresAtUtc: string };
const respond = '/staff/invitations/respond';

export default function Membership({ invite, unavailable }: { invite: string; unavailable: boolean }) {
  const { api, session } = useAuth();
  const navigate = useNavigate();
  const cache = useQueryClient();
  const [notice, setNotice] = useState('');
  const [sent, setSent] = useState(false);
  const [phone, setPhone] = useState('');
  const profile = usePersonalProfile(!!invite && sent);
  const [choice, setChoice] = useState('skip');
  const [photo, setPhoto] = useState<File>();
  const membership = useQuery({
    queryKey: ['membership', session?.user.id],
    queryFn: async ({ signal }) => (await api.get<{ membership: Profile | null }>('/staff/membership', { signal })).data,
    gcTime: 0, staleTime: 0, enabled: !invite, refetchInterval: 15000,
  });
  const review = useQuery({
    queryKey: ['invite', session?.user.id, invite],
    queryFn: async ({ signal }) => (await api.post<Review>(respond, { linkId: invite, action: 'review' }, { signal })).data,
    enabled: !!invite, retry: false, gcTime: 0, refetchOnWindowFocus: false,
  });
  const member = membership.data?.membership;
  useEffect(() => {
    if (!invite && membership.isSuccess) void cache.invalidateQueries({ queryKey: ['me', session?.user.id] });
  }, [cache, invite, membership.isSuccess, member?.id, member?.status, member?.offer?.expiresAtUtc, session?.user.id]);
  const action = useMutation({
    mutationFn: async ({ name, data }: { name: string; data?: object }) => {
      if (invite) {
        const accept = name === 'accept';
        const bytes = accept && choice === 'upload' && photo
          ? await new Promise<string>((resolve, reject) => {
              const reader = new FileReader();
              reader.onload = () => resolve(String(reader.result).split(',')[1]);
              reader.onerror = reject;
              reader.readAsDataURL(photo);
            }) : undefined;
        await api.post(respond, { linkId: invite, action: name, ...data, copyPhoto: accept && choice === 'copy', photo: bytes });
      }
      else await api.post('/staff/membership/' + member?.id + '/' + name, data);
    },
    onError: () => { if (!invite) void membership.refetch(); },
    onMutate: () => setNotice(''),
    onSuccess: async (_, { name }) => {
      if (name === 'code') {
        setSent(true);
        setNotice('Check your email for an 8-digit code. It expires in 10 minutes.');
        return;
      }
      if (name === 'profile') setNotice('Profile saved.');
      await Promise.all(['me', 'membership'].map(key => cache.invalidateQueries({ queryKey: [key] })));
      if (invite) navigate('/businesses', { replace: true });
    },
  });
  if (!invite && !member && !membership.isError) {
    return unavailable && membership.isSuccess
      ? <p className="hub-card hub-setup">Your business workspace is currently unavailable.</p>
      : null;
  }
  return <section className="card p-3 my-3 text-break">
    <h2>{invite ? 'Staff invitation' : 'My Business Membership'}</h2>
    {notice && <p role="status">{notice}</p>}
    {action.isError && <p role="alert">{toProblem(action.error).title}</p>}
    {invite && <>
      {review.isPending && <p>Checking invitation…</p>}
      {review.isError && <p role="alert">{toProblem(review.error).title}</p>}
      {review.data && <form className="d-grid gap-3" onSubmit={event => {
        event.preventDefault();
        const button = (event.nativeEvent as SubmitEvent).submitter as HTMLButtonElement;
        const name = button?.value || 'accept';
        if (name === 'decline' && !window.confirm('Decline this invitation?')) return;
        action.mutate({ name, data: Object.fromEntries(new FormData(event.currentTarget)) });
      }}>
        <strong>{review.data.business}</strong>
        <div>{review.data.roles.join(', ')} · {review.data.employmentType}</div>
        {review.data.message && <p>{review.data.message}</p>}
        <small>Expires {formatBusinessTime(review.data.expiresAtUtc)}</small>
        <p>{session?.user.firstName} {session?.user.lastName} · {session?.user.email}</p>
        <button type="button" className="btn btn-outline-success" disabled={action.isPending}
          onClick={() => action.mutate({ name: 'code' })}>{sent ? 'Resend code' : 'Email me a verification code'}</button>
        {sent && <>
          <label>Email code<input className="form-control" name="code" required inputMode="numeric" autoComplete="one-time-code" pattern="[0-9]{8}" /></label>
          <label>Work phone<input className="form-control" name="workPhone" value={phone} onChange={event => setPhone(event.target.value)}
            type="tel" required maxLength={32} /></label>
          {session?.user.phone && <button type="button" className="btn btn-link" onClick={() => setPhone(session.user.phone!)}>Copy personal phone</button>}
          <label>Emergency contact (optional)<input className="form-control" name="emergencyContact" maxLength={160} /></label>
          <label>Staff photograph<select className="form-select" value={choice}
            onChange={event => { setChoice(event.target.value); setPhoto(undefined); }}>
            <option value="skip">Skip for now</option>
            {profile.data?.photo && <option value="copy">Copy personal photograph once</option>}
            <option value="upload">Upload another photograph</option>
          </select></label>
          {choice === 'copy' && <><img width="96" alt="Staff photograph preview" src={'data:image/png;base64,' + profile.data?.photo} />
            <small>Later changes to your personal photo will not change this copy.</small></>}
          {choice === 'upload' && <PhotoPicker label="New staff photograph" select={setPhoto} />}
          <small>Accepting closes any other pending staff invitations.</small>
          <div className="d-flex flex-wrap gap-2">
            <button className="btn btn-success" value="accept" disabled={action.isPending || (choice === 'upload' && !photo)}>Accept invitation</button>
            <button className="btn btn-outline-danger" value="decline" formNoValidate disabled={action.isPending}>Decline</button>
          </div>
        </>}
      </form>}
      <Link className="mt-3" to="/businesses">Return to my account</Link>
    </>}
    {membership.isError && <button className="btn btn-outline-secondary" onClick={() => void membership.refetch()}>Retry loading membership</button>}
    {member && <>
      {member.logo && <img src={member.logo} width={58} alt="" />}
      <strong>{member.business} · {member.trainingStatus ?? member.status}</strong>
      {member.offer && <div role="status" className="card p-3 d-grid gap-2">
        <h3>Employment offer</h3>
        <strong>{member.offer.employmentType} · {member.offer.roles.join(', ')}</strong>
        <p>Accept to start today, {new Date().toLocaleDateString('en-GB', { timeZone: defaultTimeZone })}. Declining or letting the offer expire ends your membership.</p>
        <p>Expires {formatBusinessTime(member.offer.expiresAtUtc)}</p>
        <button className="btn btn-success" disabled={action.isPending} onClick={() => action.mutate({ name: 'offer/accept' })}>Accept employment</button>
        <button className="btn btn-outline-danger" disabled={action.isPending} onClick={() => {
          if (window.confirm('Decline this offer and leave the business?')) action.mutate({ name: 'offer/decline' });
        }}>Decline offer</button>
      </div>}
      <p>{member.staffId} · {member.roles.join(', ')} · {member.employmentType}<br />Joined {formatBusinessTime(member.joinedAtUtc)}</p>
      {member.status === 'Active' && <details><summary>Edit work profile</summary>
        <ProfileFields member={member} personal busy={action.isPending} save={data => action.mutate({ name: 'profile', data })} />
      </details>}
      {!member.offer && <details className="mt-3"><summary>Leave business</summary>
        <form className="d-grid gap-2" onSubmit={event => {
          event.preventDefault();
          action.mutate({ name: 'leave', data: Object.fromEntries(new FormData(event.currentTarget)) });
        }}>
          <label>Confirm password<input className="form-control" type="password" name="password" autoComplete="current-password" required /></label>
          <label><input type="checkbox" required /> I understand access ends immediately and returning requires another invitation.</label>
          <button className="btn btn-danger" disabled={action.isPending}>Confirm departure</button>
        </form>
      </details>}
    </>}
  </section>;
}
