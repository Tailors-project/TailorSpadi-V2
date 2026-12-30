import { useMutation, useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { toProblem, useAuth } from 'tailorspadi-shared';
import { formatBusinessTime } from '../time';
import { employmentTypes, type Offer } from './StaffProfile';

type Person = { id: string; staffId: string; name: string };
type Learner = Person & {
  revision: string; supervising: boolean; self: boolean; supervisorName: string; archived: boolean;
  training: {
    status: string; start: string; expected?: string; specialization: string; supervisor?: string;
    tasks: { id: string; title: string; status: string; feedback?: string }[];
    notes: { atUtc: string; author: string; text: string }[];
    skills: string; recommendation?: string; assessment?: string; completedAtUtc?: string;
    outcome?: string; offer?: Offer; employedAtUtc?: string;
  };
};
type Directory = { learners: Learner[]; owner: boolean; supervisors: Person[] };
const path = '/backoffice/staff/training';

export default function Training({ roles, reload }: { roles: string[]; reload: () => Promise<void> }) {
  const { api, session } = useAuth();
  const [selected, select] = useState('');
  const [draft, setDraft] = useState<Learner>();
  const [notice, notify] = useState('');
  const query = useQuery({
    queryKey: ['training', session?.tenant?.subdomain, session?.user.id],
    queryFn: async ({ signal }) => (await api.get<Directory>(path, { signal })).data,
    gcTime: 0, staleTime: 0, refetchInterval: 15000,
  });
  const save = useMutation({
    mutationFn: ({ id, ...body }: { id: string; revision: string; action: string; taskId?: string }) =>
      api.post(path + '/' + id, body),
    onMutate: () => notify(''),
    onSuccess: async response => {
      setDraft(undefined);
      notify(response.data.deliveryFailed ? 'Offer saved. Email failed. Ask the learner to check My Business Membership.' : 'Training updated.');
      await Promise.all([query.refetch(), reload()]);
    },
    onError: () => { void query.refetch(); },
  });
  if (query.isError) return <button onClick={() => void query.refetch()}>Retry loading training</button>;
  if (!query.data) return <p role="status">Loading training…</p>;
  const { learners, owner, supervisors } = query.data;
  if (!learners.length) return <p>{owner ? 'Invite an apprentice with the Learner role to begin training.' : 'No training assigned.'}</p>;
  const latest = learners.find(item => item.id === selected) ?? learners[0];
  const row = draft?.id === latest.id && draft.supervising === latest.supervising ? draft : latest;
  const changed = row.revision !== latest.revision;
  const t = row.training;
  const active = t.status === 'Active';
  const supervisor = row.supervising && active;

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const button = (event.nativeEvent as SubmitEvent).submitter as HTMLButtonElement;
    const action = button?.value;
    if (!action || changed) return;
    if (action === 'offer' && !window.confirm('Complete training and end learner access immediately?')) return;
    if (action === 'release' && !window.confirm('Release this learner and archive their membership?')) return;
    const form = new FormData(event.currentTarget);
    if (!form.get('expected')) form.delete('expected');
    const fields = { ...Object.fromEntries(form), roles: form.getAll('roles'), supervisor: form.get('supervisor') || null };
    save.mutate({ ...fields, id: row.id, revision: row.revision, action, taskId: button.dataset.task });
  }

  return <div className="training d-grid gap-3">
    <h2>Training</h2>
    {learners.length > 1 && <label>Learner<select value={row.id} onChange={e => { if (draft && !window.confirm('Discard unsaved training changes?')) return;
        setDraft(undefined); select(e.target.value); notify(''); save.reset(); }}>
      {learners.map(item => <option key={item.id} value={item.id}>{item.name} · {item.staffId} · {item.training.status}</option>)}
    </select></label>}
    {notice && <p role="status">{notice}</p>}
    {save.isError && <p role="alert">{toProblem(save.error).title}</p>}
    {changed && <div role="alert">This record changed. Copy your edits before reloading.
      <button onClick={() => setDraft(undefined)}>Reload training record</button>
    </div>}
    <fieldset className="d-grid gap-3" onChange={() => setDraft(row)} disabled={save.isPending || changed} key={row.id + row.revision}>
      <div><strong>{row.name} · {row.staffId}</strong>
        <p>{t.status}{row.archived && ' · Archived'} · Supervisor: {row.supervisorName}</p>
        <p>{t.specialization} · Started {t.start} · Expected {t.expected ?? 'date pending'}</p>
        {t.skills && <p>Acquired skills: {t.skills}</p>}
      </div>
      {owner && (active || t.status === 'Suspended') && <form onSubmit={submit}>
        <label>Primary supervisor<select name="supervisor" defaultValue={t.supervisor ?? ''}>
          <option value="">Business owner</option>
          {supervisors.map(person => <option key={person.id} value={person.id}>{person.name} · {person.staffId}</option>)}
        </select></label>
        <label>Training start<input type="date" name="start" required defaultValue={t.start} /></label>
        <label>Expected completion<input type="date" name="expected" required defaultValue={t.expected} /></label>
        <label>Specialization<input required name="specialization" maxLength={160} defaultValue={t.specialization} /></label>
        <button value="plan">Save training plan</button>
      </form>}
      <h3>Training tasks</h3>
      {!t.tasks.length && <p>No tasks yet.</p>}
      {t.tasks.map(task => <form key={task.id} onSubmit={submit}>
        <strong>{task.title} · {task.status}</strong>
        {task.feedback && <p>{task.feedback}</p>}
        {row.self && active && ['Assigned', 'Returned'].includes(task.status) &&
          <button value="submit" data-task={task.id}>Submit for review</button>}
        {supervisor && task.status === 'Submitted' && <>
          <label>Review feedback<textarea name="text" required maxLength={500} /></label>
          <button value="review" data-task={task.id}>Approve task</button>
          <button value="redo" data-task={task.id}>Return task</button>
        </>}
      </form>)}
      {supervisor && <>
        <form onSubmit={submit}>
          <label>New training task<input required name="text" maxLength={160} /></label>
          <button value="task">Assign training task</button>
        </form>
        <form onSubmit={submit}>
          <label>Acquired skills<textarea name="skills" required maxLength={500} defaultValue={t.skills} /></label>
          <label>Feedback<textarea name="text" required maxLength={500} /></label>
          <button value="progress">Record progress</button>
        </form>
      </>}
      {t.notes.map((note, index) => <div key={index}><small>{formatBusinessTime(note.atUtc)} · {note.author}</small><p>{note.text}</p></div>)}
      {active && !t.expected && <p>The owner must set the training dates before completion.</p>}
      {!owner && supervisor && t.expected && !t.recommendation && <form onSubmit={submit}>
        <label>Completion assessment<textarea name="text" required maxLength={500} /></label>
        <button value="recommend">Recommend completion</button>
      </form>}
      {t.recommendation && !t.completedAtUtc && <p>Awaiting owner review · {t.recommendation}</p>}
      {owner && active && t.recommendation && <form onSubmit={submit}>
        <label>Owner feedback<textarea name="text" required maxLength={500} /></label>
        <button value="return">Return with feedback</button>
        <label>Later completion date<input name="expected" type="date" /></label>
        <button value="extend">Extend training</button>
      </form>}
      {owner && active && t.expected && (supervisor || t.recommendation) && <form onSubmit={submit}>
        <label>Final skills<textarea name="skills" required maxLength={500} defaultValue={t.skills} /></label>
        <label>Final assessment<textarea name="text" required maxLength={500} defaultValue={t.recommendation} /></label>
        <h3>Complete training</h3>
        <p>Both choices end learner access immediately. Employment starts on acceptance. Declining or waiting seven days releases the learner.</p>
        <label>New employment type<select name="employmentType">
          {employmentTypes.slice(0, 3).map(type => <option key={type}>{type}</option>)}
        </select></label>
        {roles.filter(role => role !== 'Learner').map(role => <label key={role}><input type="checkbox" name="roles" value={role} /> {role}</label>)}
        <button value="offer">Complete and offer employment</button>
        <button value="release">Complete and release</button>
      </form>}
      {t.completedAtUtc && <div>
        <p>Completed {formatBusinessTime(t.completedAtUtc)} · {t.assessment}</p>
        {t.offer && <p>{t.offer.employmentType} · {t.offer.roles.join(', ')} · {t.outcome ?? 'Offer expires ' + formatBusinessTime(t.offer.expiresAtUtc)}</p>}
        {t.employedAtUtc && <p>Employment started {formatBusinessTime(t.employedAtUtc)}</p>}
      </div>}
    </fieldset>
  </div>;
}
