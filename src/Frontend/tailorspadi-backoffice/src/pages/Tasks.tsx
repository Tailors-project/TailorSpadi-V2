import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useRef, useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { DesignPhotos, toProblem, useAccessKey, useAuth, useBusinessAccess } from 'tailorspadi-shared';
import { formatBusinessTime } from '../time';

type Person = { id: string; name: string; roles: string[]; skills: string; active: boolean; stages: string[]; assists: string[] };
type Task = {
  orderId: string; orderNumber: string; number: string; revision: number; garment: number; stage: string;
  status: string; result?: string; priority: string; taskPriority?: string; deadline?: string; due: string;
  primary?: string; assistants?: string[]; responsibility?: string; canComplete: boolean; canOverlap: boolean;
  canRequest: boolean; request?: { requester: string; reason: string };
  issues: { id: string; category: string; description: string; blocking: boolean; resolution?: string; photo?: string; canResolve: boolean }[];
  history: { atUtc: string; name: string; action: string; note: string }[];
};
type Garment = {
  name: string; photos?: string[]; instructions: string; completionDate: string; photo?: string; options: Record<string, string>;
  fabricProvider: string; fabric?: { type?: string; colour?: string; quantity?: number; unit?: string; notes?: string; photos?: string[] };
  measurements: Record<string, number>; measurementGuide?: string; unit: string; orderPriority?: string; garmentPriority?: string;
};
type Target = Pick<Task, 'orderId' | 'revision' | 'garment' | 'stage'>;
type Report = Target & { number: string; category: string; description: string; id: string };
type Board = { reports: Report[]; today: string; tasks: Task[]; people: Person[]; garments: Record<string, Garment> };
type Save = (tasks: Target[], action: string, fields?: object, done?: () => void) => void;
const priorities = ['Urgent', 'High', 'Normal'];
const categories = ['Insufficient or damaged fabric', 'Missing or incorrect measurements', 'Unclear design instructions',
  'Equipment problems', 'Customer clarification required', 'Other'];
const key = (task: Task) => task.number + '/' + task.stage;

export function group(task: Task, today: string) {
  return task.result ? 'Completed' : task.due < today ? 'Overdue' : task.due === today ? 'Due Today' : 'Upcoming';
}

export function workload(tasks: Task[], person: Person, today: string) {
  const active = tasks.filter(task => !task.result && (task.primary === person.id || task.assistants?.includes(person.id)));
  const primary = active.filter(task => task.primary === person.id).length;
  return { person, total: active.length, primary, assisting: active.length - primary,
    overdue: active.filter(task => task.due < today).length, due: active.filter(task => task.due === today).length,
    blocked: active.filter(task => task.status === 'Blocked').length };
}

function Assign({ board, save, initial }: { board: Board; save: Save; initial?: string }) {
  const [order, choose] = useState(initial ?? '');
  const [selected, select] = useState<string[]>([]);
  const [employee, pick] = useState('');
  const [assist, assisting] = useState(false);
  const [replace, replacing] = useState(false);
  const [sort, sorting] = useState(false);
  const pending = board.tasks.filter(task => !task.result);
  const rows = pending.filter(task => task.orderId === order);
  const targets = rows.filter(task => selected.includes(key(task)));
  const eligible = (row: Task, person: Person) => assist
    ? row.primary && row.primary !== person.id && !row.assistants?.includes(person.id) && person.assists.includes(row.stage)
    : (!row.primary || replace) && row.primary !== person.id && person.stages.includes(row.stage);
  const workers = board.people.filter(person => targets.some(task => eligible(task, person)))
    .map(person => workload(board.tasks, person, board.today))
    .sort((a, b) => sort ? a.total - b.total : a.person.name.localeCompare(b.person.name));
  const chosen = workers.find(item => item.person.id === employee)?.person;
  const allowed = chosen ? targets.filter(task => eligible(task, chosen)) : [];
  function toggle(tasks: Task[], checked: boolean) {
    const next = new Set(selected);
    tasks.forEach(task => checked ? next.add(key(task)) : next.delete(key(task)));
    select([...next]);
  }
  return <details className="order-panel" open={!!initial}>
    <summary>Assign or reassign work</summary>
    <label>Order<select value={order} onChange={e => { choose(e.target.value); select([]); pick(''); }}>
      <option value="">Select order</option>
      {[...new Map(pending.map(t => [t.orderId, t.orderNumber]))].map(([id, number]) => <option key={id} value={id}>{number}</option>)}
    </select></label>
    {!!rows.length && <>
      <label><input type="checkbox" checked={targets.length === rows.length} onChange={e => toggle(rows, e.target.checked)} /> Entire order</label>
      {[...new Set(rows.map(t => t.number))].map(number => {
        const pieces = rows.filter(t => t.number === number);
        return <div className="work-row" key={number}>
          <label><input type="checkbox" checked={pieces.every(t => selected.includes(key(t)))} onChange={e => toggle(pieces, e.target.checked)} /> {number}</label>
          {pieces.map(t => <label key={key(t)}><input type="checkbox" checked={selected.includes(key(t))}
            onChange={e => toggle([t], e.target.checked)} /> {t.stage} · {board.people.find(p => p.id === t.primary)?.name ?? 'Unassigned'}</label>)}
        </div>;
      })}
      <label><input type="checkbox" checked={assist} onChange={e => { assisting(e.target.checked); pick(''); }} /> Add as assistant</label>
      {!assist && <label><input type="checkbox" checked={replace} onChange={e => replacing(e.target.checked)} /> Replace existing primary assignments</label>}
      <label><input type="checkbox" checked={sort} onChange={e => sorting(e.target.checked)} /> Lowest workload first</label>
      {!!targets.length && !workers.length && <p>No eligible employees for this selection.</p>}
      {workers.map(({ person, primary, assisting, total, overdue, due, blocked }) =>
        <label className="work-person" key={person.id}><input type="radio" name="employee" checked={employee === person.id} onChange={() => pick(person.id)} />
          {' '}{person.name} · {person.roles.join(', ')} · {person.skills}
          <small>{total} active ({primary} primary, {assisting} assisting) · {due} due today · {blocked} blocked</small>
          {!!overdue && <strong className="text-danger">{overdue} overdue</strong>}
        </label>)}
      {chosen && <>
        <h3>Review assignments</h3>
        {targets.map(t => <p key={key(t)}>{t.number} · {t.stage} · {allowed.includes(t) ? chosen.name : <strong>Unchanged · check eligibility or existing assignment</strong>}</p>)}
        <button className="studio-primary" onClick={() => save(allowed, assist ? 'assist' : 'assign', { employee, replace })}>Confirm assignments ({allowed.length})</button>
      </>}
      {!!targets.length && !assist && targets.some(t => t.primary) && <button onClick={() => {
        if (window.confirm('Remove primary assignments and assistants from all selected tasks?')) save(targets, 'unassign');
      }}>Return selected to queue</button>}
    </>}
  </details>;
}

function TaskDetails({ task: latest, garment, people, all, save, pin }: {
  pin: (editing: boolean) => void;
  task: Task; garment: Garment; people: Person[]; all: boolean; save: Save;
}) {
  const [draft, edit] = useState<Task>();
  const task = draft ?? latest;
  const changed = task.revision !== latest.revision;
  const dirty = useRef(new Set<HTMLFormElement>());
  function reset() {
    dirty.current.clear();
    edit(undefined);
    setPhotos([]);
    pin(false);
  }
  const [photos, setPhotos] = useState<string[]>([]);
  const person = (id?: string) => people.find(row => row.id === id);
  const ready = ['Available', 'In progress'].includes(task.status);
  const fabric = garment.fabric;
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const button = (event.nativeEvent as SubmitEvent).submitter as HTMLButtonElement;
    if (!button || changed) return;
    const form = event.currentTarget;
    const data = new FormData(form);
    save([task], button.value, { ...Object.fromEntries(data), blocking: data.has('blocking'), photo: photos[0],
      issue: button.dataset.issue, priority: data.get('priority') || null, deadline: data.get('deadline') || null },
      () => {
        dirty.current.delete(form);
        if (!dirty.current.size) reset();
        else {
          form.reset();
          if (button.value === 'issue') setPhotos([]);
        }
      });
  }
  return <details>
    <summary>Details and actions</summary>
    {changed && <p role="alert">The order changed. Copy any unsaved notes before reloading.
      <button onClick={reset}>Reload task</button>
    </p>}
    <fieldset disabled={!!changed} key={task.revision} onChange={event => {
      const form = (event.target as HTMLElement).closest('form');
      if (form) dirty.current.add(form);
      edit(task);
      pin(true);
    }}>
    <DesignPhotos photos={garment.photos?.length ? garment.photos : garment.photo ? [garment.photo] : []} />
    {all && <p>Primary · {person(task.primary)?.name ?? 'Unassigned'} {task.primary && !person(task.primary)?.active && '(inactive)'}</p>}
    {all && task.assistants?.map(id => <p key={id}>Assistant · {person(id)?.name} {!task.result &&
      <button onClick={() => save([task], 'unassign', { employee: id })}>Remove assistant</button>}</p>)}
    <p>{Object.entries(garment.options).map(([name, value]) => name + ': ' + value).join(' · ')}</p>
    <p>{Object.entries(garment.measurements).map(([name, value]) => name + ' ' + value + garment.unit).join(' · ')} {garment.measurementGuide}</p>
    <p>Fabric · {garment.fabricProvider} {fabric?.type} {fabric?.colour} {fabric?.quantity} {fabric?.unit} {fabric?.notes}</p>
    <DesignPhotos photos={fabric?.photos ?? []} />
    {task.issues.map(issue => <div key={issue.id}>
      <strong>{issue.category} {issue.blocking && !issue.resolution && '· Blocking'}</strong><p>{issue.description}</p>
      {issue.photo && <DesignPhotos photos={[issue.photo]} />}
      {issue.resolution ? <p>Resolved · {issue.resolution}</p> : issue.canResolve && <form onSubmit={submit}>
        <label>Resolution note<textarea required name="note" maxLength={500} /></label>
        <button value="resolve" data-issue={issue.id}>Resolve issue</button>
      </form>}
    </div>)}
    {!task.result && <>
      {task.canComplete && ready && <form onSubmit={submit}>
        {task.status === 'Available' && <button value="start">Start task</button>}
        {['Fitting', 'Quality check'].includes(task.stage) && <label>Observations and adjustments<textarea name="note" maxLength={500} /></label>}
        <button value="complete" className="studio-primary">Complete stage</button>
        {['Fitting', 'Quality check'].includes(task.stage) && <button value="correct">Return for corrections</button>}
      </form>}
      {task.canOverlap && task.status === 'Waiting for previous stage' && <button onClick={() => save([task], 'overlap')}>Allow overlapping work</button>}
      <form onSubmit={submit}>
        <label>Production note or reason<textarea required name="note" maxLength={500} /></label>
        <button value="note">Add note</button>
        {task.canRequest && <button value="request">Request reassignment</button>}
        {task.request && all && <button value="decline">Decline reassignment</button>}
      </form>
      {task.request && <p>Reassignment requested · {all && <strong>{person(task.request.requester)?.name} ({task.primary === task.request.requester ? 'Primary' : 'Assistant'}) · </strong>}{task.request.reason} {all && '· Replace or remove the requester to approve.'}</p>}
      <details><summary>Report issue</summary>
        <form onSubmit={submit}>
          <label>Category<select name="category">{categories.map(c => <option key={c}>{c}</option>)}</select></label>
          <label>Description<textarea name="note" maxLength={500} /></label>
          <DesignPhotos limit={1} photos={photos} change={setPhotos} />
          <label><input type="checkbox" name="blocking" /> Work cannot continue</label>
          <button value="issue">Submit issue</button>
        </form>
      </details>
      {all && <details><summary>Deadlines and priority</summary>
        <form onSubmit={submit}>
          <label>Stage deadline<input type="date" name="deadline" defaultValue={task.deadline} max={garment.completionDate} /></label>
          <small>Leave blank to use {garment.completionDate}.</small><button value="deadline">Save deadline</button>
        </form>
        {(['orderPriority', 'garmentPriority', 'taskPriority'] as const).map(scope => <form key={scope} onSubmit={submit}>
          <label>{scope.replace('Priority', ' priority')}<select name="priority" defaultValue={(scope === 'taskPriority' ? task.taskPriority : garment[scope]) ?? ''}>
            <option value="">Inherit</option>{priorities.map(p => <option key={p}>{p}</option>)}
          </select></label><button value={scope}>Save priority</button>
        </form>)}
      </details>}
    </>}
    </fieldset>
    {!!task.history.length && <details><summary>Activity history</summary>
      {task.history.map((entry, i) => <p key={i}>{formatBusinessTime(entry.atUtc)} · {entry.name} · {entry.action} · {entry.note}</p>)}
    </details>}
  </details>;
}

export default function Tasks() {
  const { api, session } = useAuth();
  const can = useBusinessAccess();
  const scope = useAccessKey();
  const client = useQueryClient();
  const [params, setParams] = useSearchParams();
  const all = can('AssignWork') && params.has('all');
  const [pinned, setPinned] = useState<string[]>([]);
  const [priority, setPriority] = useState('');
  const [search, setSearch] = useState('');
  const query = useQuery({
    queryKey: ['work', session?.tenant?.subdomain, session?.user.id, scope, all],
    queryFn: async ({ signal }) => (await api.get<Board>('/backoffice/orders/tasks', { params: { all }, signal })).data,
    gcTime: 0, staleTime: 0, refetchInterval: 15000, retry: false,
  });
  const update = useMutation({
    mutationFn: async ({ tasks, action, fields }: { tasks: Target[]; action: string; fields?: object }) => {
      const { orderId, revision } = tasks[0];
      const targets = tasks.map(({ garment, stage }) => ({ garment, stage }));
      return (await api.post<{ updated: number }>('/backoffice/orders/' + orderId + '/tasks', { revision, targets, action, ...fields })).data;
    },
    onSettled: async () => {
      await Promise.all(['work', 'orders'].map(name => client.invalidateQueries({ queryKey: [name] })));
    },
  });
  const save: Save = (tasks, action, fields, done) => update.mutate({ tasks, action, fields }, { onSuccess: done });
  if (query.isError && (!query.data || toProblem(query.error).status === 403 || toProblem(query.error).status === 401)) return <p role="alert">{toProblem(query.error).title} <button onClick={() => void query.refetch()}>Retry</button></p>;
  if (!query.data) return <p role="status">Loading tasks…</p>;
  const board = query.data;
  const tabs = ['All Tasks', 'Overdue', 'Due Today', 'Upcoming', 'In Progress', 'Completed', ...(all ? ['Unassigned', 'Assigned', 'Blocked', 'Reassignment'] : [])];
  const matches = (task: Task, tab: string) => tab === 'All Tasks' || group(task, board.today) === tab ||
    (tab === 'In Progress' && task.status === 'In progress') || (tab === 'Unassigned' && !task.primary && !task.result) ||
    (tab === 'Assigned' && task.primary && !task.result) || (tab === 'Blocked' && task.status === 'Blocked') || (tab === 'Reassignment' && task.request);
  const rows = board.tasks.filter(t => (!priority || t.priority === priority) &&
    (t.number + ' ' + t.stage + ' ' + board.garments[t.number].name).toLowerCase().includes(search.trim().toLowerCase()));
  const selected = params.get('filter');
  const filter = tabs.find(tab => tab.toLowerCase() === selected || tab === 'Assigned' && selected === 'workload') ?? 'All Tasks';
  const rank = (t: Task) => tabs.indexOf(group(t, board.today));
  const displayed = new Set(rows.filter(t => matches(t, filter)));
  const visible = board.tasks.filter(t => displayed.has(t) || pinned.includes(key(t))).sort((a, b) => rank(a) - rank(b) ||
    priorities.indexOf(a.priority) - priorities.indexOf(b.priority) || a.due.localeCompare(b.due));
  return <section className="order-page work-board">
    <div className="order-heading"><h1>{all ? 'Workshop assignments' : 'My Tasks'}</h1>
      {can('AssignWork') && <button onClick={() => { setParams(all ? {} : { all: '1' }); setPinned([]); update.reset(); }}>
        {all ? 'My Tasks' : 'Manage assignments'}</button>}
    </div>
    {update.isError && <p role="alert">{toProblem(update.error).title}</p>}
    {update.isSuccess && <p role="status">Updated {update.data.updated} task(s).</p>}
    {query.isError && <p role="alert">Could not refresh tasks. <button onClick={() => void query.refetch()}>Retry</button></p>}
    <fieldset disabled={update.isPending || query.isError}>
      {board.reports.map(report => <form key={report.id} className="order-panel" onSubmit={e => {
        e.preventDefault();
        save([report], 'resolve', { issue: report.id, note: new FormData(e.currentTarget).get('note') });
      }}>
        <h2>Your reported issue · {report.number} · {report.stage}</h2>
        <p>{report.category} · {report.description}</p>
        <label>Resolution note<textarea name="note" required maxLength={500} /></label>
        <button>Resolve issue</button>
      </form>)}
      {all && <Assign board={board} save={save} initial={params.get('order') ?? undefined} />}
      <div className="work-row">
        <label>Find task<input type="search" value={search} onChange={e => setSearch(e.target.value)} placeholder="Garment, style or stage" /></label>
        <label>Priority<select value={priority} onChange={e => setPriority(e.target.value)}>
          <option value="">All priorities</option>{priorities.map(p => <option key={p}>{p}</option>)}</select></label>
      </div>
      <nav className="work-row" aria-label="Task filters">{tabs.map(tab =>
        <button key={tab} aria-pressed={filter === tab} className={filter === tab ? 'studio-primary' : ''} onClick={() => {
          const next = new URLSearchParams(params);
          next.set('filter', tab.toLowerCase());
          setParams(next);
        }}>
          {tab} ({rows.filter(t => matches(t, tab)).length})</button>)}</nav>
      {!visible.length && <p>No matching tasks.</p>}
      {visible.map(t => {
        const garment = board.garments[t.number];
        return <article className="order-panel" key={key(t)}>
          <div className="work-row">
            {garment.photo && <img width={72} height={72} alt={garment.name} src={garment.photo} />}
            <div><h2>{garment.name} · {t.stage}</h2>
              {all && can('ViewOrders') ? <Link to={'/backoffice/orders/' + t.orderId}>{t.number}</Link> : t.number}
            </div>
          </div>
          <div className="work-row">
            <strong className={t.due < board.today && !t.result ? 'text-danger' : ''}>{group(t, board.today)} · {t.due}</strong>
            <span>{t.priority} · {t.status}</span><strong>{t.responsibility ?? (t.primary ? 'Assigned' : 'Unassigned')}</strong>
          </div>
          <p>{garment.instructions}</p>
          {!displayed.has(t) && <small>Kept here while you edit.</small>}
          <TaskDetails key={String(all)} pin={editing => setPinned(current => editing
            ? [...new Set([...current, key(t)])] : current.filter(id => id !== key(t)))} task={t} garment={garment} people={board.people} all={all} save={save} />
        </article>;
      })}
    </fieldset>
  </section>;
}
