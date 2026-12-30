import { useState, type FormEvent } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { Link, useLocation } from 'react-router-dom';
import { ProblemAlert, StyleForm, toProblem, useAuth } from 'tailorspadi-shared';
import { formatBusinessTime } from './time';
import { apiClient } from './api/client';

const roles = ['Super', 'Operations', 'Support', 'Subscription'];
type Account = { id: string; email: string; role: string; status: string; self: boolean };
type Invitation = { id: string; email: string; role: string; expiresAtUtc: string; expired: boolean };
type Change = { action: string; id?: string; role?: string; email?: string };

export function AcceptInvitation() {
  const { hash } = useLocation();
  const token = new URLSearchParams(hash.slice(1)).get('token');
  const accept = useMutation({
    mutationFn: async (password: string) => {
      await apiClient.post('/admin/auth/accept', { token, password });
    },
  });
  return <StyleForm>
    <p className="eyebrow">Platform administration</p>
    <h1>Accept invitation</h1>
    {accept.isSuccess ? <p>Email verified. <Link to="/admin/login">Sign in as an administrator</Link></p>
      : !token ? <p role="alert">Open the invitation link from your email.</p>
      : <form onSubmit={event => {
        event.preventDefault();
        accept.mutate(String(new FormData(event.currentTarget).get('password')));
      }}>
        <p>This link verifies your email when you create your password.</p>
        <label className="form-label">New password
          <input className="form-control" name="password" type="password" autoComplete="new-password" minLength={7} maxLength={128} required />
        </label>
        {accept.error && <ProblemAlert message={toProblem(accept.error).title} />}
        <button className="btn btn-primary" disabled={accept.isPending}>Verify email and create account</button>
      </form>}
  </StyleForm>;
}

function RoleSelect({ role = 'Support' }: { role?: string }) {
  return <label>Administrator role
    <select className="form-select" name="role" defaultValue={role}>
      {roles.map(name => <option key={name} value={name}>{name} Admin</option>)}
    </select>
  </label>;
}

export function Accounts() {
  const { api, logout } = useAuth();
  const [notice, setNotice] = useState('');
  const list = useQuery({
    queryKey: ['administrators'], gcTime: 0, staleTime: 0, retry: false,
    queryFn: async () => (await api.get<{ accounts: Account[]; invitations: Invitation[] }>('/admin/accounts')).data,
  });
  const change = useMutation({
    mutationFn: async (input: Change) => (await api.post<{ deliveryFailed: boolean }>('/admin/accounts', input)).data,
    onMutate: () => setNotice(''),
    onSuccess: async (result, input) => {
      if (input.action === 'role' && list.data?.accounts.some(row => row.self && row.id === input.id)) {
        await logout();
        return;
      }
      setNotice(result.deliveryFailed ? 'Email delivery failed. Resend the invitation.' :
        ['invite', 'resend'].includes(input.action) ? 'Invitation sent.' : 'Changes saved.');
      await list.refetch();
    },
  });
  function submit(event: FormEvent<HTMLFormElement>, account?: Account) {
    event.preventDefault();
    const fields = new FormData(event.currentTarget);
    const role = String(fields.get('role'));
    if (!account) {
      change.mutate({ action: 'invite', email: String(fields.get('email')), role });
    } else if (role !== account.role && window.confirm('Change ' + account.email + ' to ' + role + ' Admin and sign them out?')) {
      change.mutate({ action: 'role', id: account.id, role });
    }
  }
  function manage(action: string, row: Account | Invitation) {
    const warning = action === 'archive' ? ' Archived accounts cannot be reactivated.' : '';
    if (window.confirm(action[0].toUpperCase() + action.slice(1) + ' for ' + row.email + '?' + warning)) {
      change.mutate({ action, id: row.id });
    }
  }
  if (list.error) return <ProblemAlert message={toProblem(list.error).title} />;
  if (!list.data) return <p role="status">Loading administrators…</p>;
  return <>
    <h1>Administrators</h1>
    <fieldset disabled={change.isPending}>
      <form className="admin-fields" onSubmit={submit}>
        <label>Email address<input type="email" className="form-control" name="email" required maxLength={254} /></label>
        <RoleSelect />
        <button className="btn btn-primary">Invite administrator</button>
      </form>
      <p>Invitations expire after 24 hours. Resending replaces the previous link.</p>
      {notice && <p role="status">{notice}</p>}
      {change.error && <ProblemAlert message={toProblem(change.error).title} />}
      <h2>Invitations</h2>
      {!list.data.invitations.length && <p>No open invitations.</p>}
      {list.data.invitations.map(invite => <article key={invite.id}>
        <strong>{invite.email}</strong>
        <p>{invite.role} Admin · {invite.expired ? 'Expired' : 'Expires'} {formatBusinessTime(invite.expiresAtUtc)}</p>
        <div className="admin-fields">
          <button className="btn btn-outline-primary" onClick={() => manage('resend', invite)}>Resend</button>
          <button className="btn btn-outline-danger" onClick={() => manage('cancel', invite)}>Cancel invitation</button>
        </div>
      </article>)}
      <h2>Accounts</h2>
      {list.data.accounts.map(row => <article key={row.id + row.role}>
        <strong>{row.email}{row.self && ' (you)'}</strong>
        <p>{row.role} Admin · {row.status}</p>
        {row.status !== 'Archived' && <form className="admin-fields" onSubmit={event => submit(event, row)}>
          <RoleSelect role={row.role} />
          <button className="btn btn-outline-primary">Save role</button>
          {!row.self && <>
            {row.status === 'Active'
              ? <button type="button" className="btn btn-outline-danger" onClick={() => manage('deactivate', row)}>Deactivate</button>
              : <button type="button" className="btn btn-outline-primary" onClick={() => manage('reactivate', row)}>Reactivate</button>}
            <button type="button" className="btn btn-outline-danger" onClick={() => manage('archive', row)}>Archive</button>
          </>}
        </form>}
      </article>)}
    </fieldset>
  </>;
}
