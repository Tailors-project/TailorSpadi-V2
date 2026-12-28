import { useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { toProblem, useAuth } from 'tailorspadi-shared';
import { formatBusinessTime } from '../time';
import { ProfileFields, type Profile, employmentTypes } from './StaffProfile';

const roles = ['Manager', 'Receptionist', 'Cutter', 'Tailor/Sewer', 'Finishing Staff', 'Learner'];
const path = '/backoffice/staff';
type Invitation = {
  id: string; email: string; employmentType: string; roles: string[]; skills: string; message: string;
  status: string; sentAtUtc: string; expiresAtUtc: string; acceptedAtUtc?: string; link?: string;
};
type Directory = { members: Profile[]; invitations: Invitation[] };

export default function Staff() {
  const { api, session } = useAuth();
  const [tab, setTab] = useState('All Staff');
  const [editing, setEditing] = useState<Invitation | 'new'>();
  const [search, setSearch] = useState('');
  const [role, setRole] = useState('');
  const [type, setType] = useState('');
  const [status, setStatus] = useState('');
  const [notice, setNotice] = useState('');
  const query = useQuery({
    queryKey: ['staff', session?.tenant?.subdomain, session?.user.id],
    queryFn: async ({ signal }) => (await api.get<Directory>(path, { signal })).data,
    gcTime: 0, staleTime: 0,
  });
  const change = useMutation({
    mutationFn: ({ url, data, edit }: { url: string; data?: object; edit?: boolean }) =>
      edit ? api.put(path + url, data) : api.post(path + url, data ?? {}),
    onMutate: () => setNotice(''),
    onSuccess: async (response, { url }) => {
      setEditing(undefined);
      if (url.startsWith('/invitations')) selectTab('Invitations');
      setNotice(response.data?.deliveryFailed
        ? 'Invitation saved, but email delivery failed. Copy the link or resend the invitation.'
        : 'Changes saved.');
      await query.refetch();
    },
    onError: () => void query.refetch(),
  });

  function selectTab(next: string) {
    setTab(next);
    setStatus('');
    setSearch('');
    setType('');
    setRole('');
    setEditing(undefined);
    setNotice('');
    change.reset();
  }

  function matches(item: Invitation | Profile) {
    const terms = 'staffId' in item ? [item.name, item.staffId, item.workPhone, item.email] : [item.email];
    return (!role || item.roles.includes(role)) && (!type || item.employmentType === type) &&
      (!status || item.status === status) && terms.join(' ').toLowerCase().includes(search.trim().toLowerCase());
  }

  const invite = editing === 'new' ? undefined : editing;
  const invitations = tab === 'Invitations';
  const former = tab === 'Former Staff';
  const members = query.data?.members.filter(row => Boolean(row.endedAtUtc) === former && matches(row)) ?? [];
  const requests = query.data?.invitations.filter(matches) ?? [];
  const statuses = invitations ? ['Pending', 'Accepted', 'Expired', 'Cancelled', 'Declined', 'Unavailable']
    : former ? ['Removed', 'Voluntary exit'] : ['Active', 'Deactivated'];

  return <section className="order-page staff-page">
    <header className="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-3">
      <h1>Staff management</h1>
      <button className="studio-primary" onClick={() => { selectTab('Invitations'); setEditing('new'); }}>Invite staff</button>
    </header>
    <nav aria-label="Staff sections" className="d-flex flex-wrap gap-2 mb-3">
      {['All Staff', 'Invitations', 'Former Staff'].map(name => <button key={name} aria-pressed={tab === name}
        className={tab === name ? 'studio-primary' : ''} onClick={() => selectTab(name)}>{name}</button>)}
    </nav>
    {notice && <p role="status">{notice}</p>}
    {change.isError && <p role="alert">{toProblem(change.error).title}</p>}
    {editing && <form key={invite?.id ?? 'new'} className="card p-3 mb-3 d-grid gap-3" onSubmit={event => {
      event.preventDefault();
      const form = new FormData(event.currentTarget);
      if (!form.getAll('roles').length) { setNotice('Select at least one role.'); return; }
      const data = { ...Object.fromEntries(form), roles: form.getAll('roles'), email: invite?.email ?? form.get('email'),
        sendEmail: form.has('sendEmail') };
      change.mutate({ url: '/invitations' + (invite ? '/' + invite.id : ''), data, edit: !!invite });
    }}>
      <h2>{invite ? 'Edit invitation' : 'Invite a team member'}</h2>
      <label>Email address<input type="email" name="email" required maxLength={254} readOnly={!!invite} defaultValue={invite?.email} /></label>
      <label>Employment type<select name="employmentType" defaultValue={invite?.employmentType}>
        {employmentTypes.map(value => <option key={value}>{value}</option>)}
      </select></label>
      <fieldset><legend className="fs-6">Roles · Select one or more</legend>
        <div className="d-flex flex-wrap gap-3">{roles.map(value => <label key={value}>
          <input type="checkbox" name="roles" value={value} defaultChecked={invite?.roles.includes(value)} /> {value}</label>)}</div>
        <small>Use the Learner role for apprentices.</small>
      </fieldset>
      <label>Skills (optional)<input name="skills" maxLength={160} defaultValue={invite?.skills} /></label>
      <label>Personal message (optional)<textarea name="message" maxLength={500} defaultValue={invite?.message} /></label>
      <label><input type="checkbox" name="sendEmail" defaultChecked /> Send by email</label>
      <small>Copy the invitation link after saving. It expires in seven days.{invite && ' Saving replaces the previous link.'}</small>
      <div className="d-flex flex-wrap gap-2"><button className="studio-primary" disabled={change.isPending}>Save invitation</button>
        <button type="button" onClick={() => setEditing(undefined)}>Cancel</button></div>
    </form>}
    <div className="staff-filters mb-3">
      <label>Search<input type="search" placeholder={invitations ? 'Email' : 'Name, ID, phone or email'} value={search} onChange={e => setSearch(e.target.value)} /></label>
      <label>Role<select value={role} onChange={e => setRole(e.target.value)}><option value="">All roles</option>
        {roles.map(value => <option key={value}>{value}</option>)}</select></label>
      <label>Employment<select value={type} onChange={e => setType(e.target.value)}><option value="">All types</option>
        {employmentTypes.map(value => <option key={value}>{value}</option>)}</select></label>
      <label>Status<select value={status} onChange={e => setStatus(e.target.value)}><option value="">All statuses</option>
        {statuses.map(value => <option key={value}>{value}</option>)}</select></label>
    </div>
    {query.isPending ? <p role="status">Loading staff…</p> : query.isError ? <p role="alert">Could not load staff.
      <button onClick={() => void query.refetch()}>Retry</button></p> :
      (invitations ? !requests.length : !members.length) ? <p>No matching {invitations ? 'invitations' : 'staff'}.</p> :
      <table className="table staff-list">
        <thead><tr><th>{invitations ? 'Invitation' : 'Employee'}</th><th>Roles</th><th>Status</th><th>Details</th></tr></thead>
        <tbody>{invitations ? requests.map(row => <tr key={row.id}>
          <td>{row.email}<br /><small>{row.employmentType}</small></td><td>{row.roles.join(', ')}</td>
          <td>{row.status}</td><td><details><summary>Invitation details</summary>
            <p>Issued {formatBusinessTime(row.sentAtUtc)}<br />Expires {formatBusinessTime(row.expiresAtUtc)}
              {row.acceptedAtUtc && <><br />Accepted {formatBusinessTime(row.acceptedAtUtc)}</>}</p>
            <div className="d-flex gap-2 flex-wrap">
              {row.link && <><button onClick={async () => {
                try { await navigator.clipboard.writeText(row.link!); setNotice('Invitation link copied.'); }
                catch { window.prompt('Copy invitation link', row.link); }
              }}>Copy link</button>
                <button onClick={() => { setEditing(row); window.scrollTo(0, 0); }}>Edit</button>
                <button disabled={change.isPending} onClick={() => {
                  if (window.confirm('Cancel this invitation?')) change.mutate({ url: '/invitations/' + row.id + '/cancel' });
                }}>Cancel invitation</button></>}
              {(row.link || row.status === 'Expired') && <button disabled={change.isPending} onClick={() => {
                if (window.confirm('Send a new email and invalidate the previous link?')) change.mutate({ url: '/invitations/' + row.id + '/resend' });
              }}>Resend</button>}
            </div></details></td>
        </tr>) : members.map(row => <tr key={row.id}>
          <td><strong>{row.name}</strong><br />{row.staffId}<br />{row.email}</td>
          <td>{row.roles.map(value => <span key={value} className="badge text-bg-light me-1">{value}</span>)}<br />{row.employmentType}</td>
          <td>{row.status}</td><td><details><summary>View profile</summary>
            <p>Joined {formatBusinessTime(row.joinedAtUtc)}{row.endedAtUtc && <><br />Left {formatBusinessTime(row.endedAtUtc)}</>}</p>
            {former ? <p>{row.workPhone} · {row.skills}</p> : <>
              <ProfileFields member={row} busy={change.isPending} save={data => change.mutate({ url: '/' + row.id + '/profile', data })} />
              <div className="d-flex flex-wrap gap-2 mt-3">
                {[row.status === 'Active' ? 'Deactivate' : 'Reactivate', 'Remove'].map(label => <button key={label}
                  disabled={change.isPending} onClick={() => {
                    if (window.confirm(label + ' ' + row.name + '?')) change.mutate({ url: '/' + row.id + '/' + label.toLowerCase() });
                  }}>{label}</button>)}
              </div></>}
          </details></td>
        </tr>)}</tbody>
      </table>}
  </section>;
}
