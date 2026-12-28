import { useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import { toProblem, useAuth } from 'tailorspadi-shared';

type Role = { name: string; permissions: string[]; disabled: boolean; custom: boolean };
type Member = { id: string; staffId: string; name: string; roles: string[]; grants: string[]; restrictions: string[]; effective: string[]; employmentType: string };
export type Access = {
  roles: Role[]; actions: string[]; members: Member[]; version: string; requires: Record<string, string[]>;
};
type Preview = {
  confirmation: string; added: string[]; removed: string[]; pendingCount: number;
  changes: { before: Member; after: Member }[];
};

const groups = {
  'Dashboard': ['ViewDashboard'],
  'Styles and catalog': ['ViewStyles', 'ManageCatalog'],
  'Customers and measurements': ['ViewCustomers', 'EditCustomers', 'RecordMeasurements'],
  'Orders and quotations': ['ViewOrders', 'EditOrders', 'CreateWalkIns', 'ReviewRequests', 'ManageQuotes', 'ApplyDiscounts', 'CancelOrders', 'PrintOrders'],
  'Production and assignments': ['ViewAssignedWork', 'UpdateCutting', 'UpdateSewing', 'UpdateFinishing', 'ManageAssignedFittings', 'ViewWorkshop', 'ManageProduction', 'AssignWork', 'ManageFittings', 'QualityChecks', 'MarkReady', 'SkipStages'],
  'Payments and receipts': ['ViewBalances', 'RecordPayments', 'CorrectPayments', 'PrintReceipts'],
  'Pickup and delivery': ['ConfirmHandover', 'ManageDelivery'],
  'Reports': ['ViewOperations', 'ViewFinancialReports'],
  'Staff and learners': ['ViewStaff', 'InviteStaff', 'AssignRoles', 'EditStaff', 'ChangeStaffStatus', 'RemoveStaff', 'ViewEmergencyContacts', 'ManageInternalNotes', 'SuperviseLearners'],
  'Business settings': ['EditBusinessSettings'],
  'Subscriptions': ['ViewSubscription'],
};

const help: Record<string, string> = {
  ViewStaff: 'Read the staff directory and employment history.',
  InviteStaff: 'Invite staff and manage invitations for roles within your authority.',
  AssignRoles: 'Change existing role assignments for other employees within your authority.',
  EditStaff: 'Update work details, employment type and photographs.',
  ChangeStaffStatus: 'Deactivate or reactivate another employee.',
  RemoveStaff: 'End employment and preserve the former staff record.',
  ViewEmergencyContacts: 'Read emergency contacts on staff profiles.',
  ManageInternalNotes: 'Read and update private notes about other employees.',
  SuperviseLearners: 'Review training tasks for assigned learners.',
  ViewDashboard: 'See a summary of business activity.',
  ViewStyles: 'See styles and their listed prices.',
  ManageCatalog: 'Create and update styles, photos and categories.',
  ViewCustomers: 'Find customer records and view contact details.',
  EditCustomers: 'Register customers and update their details.',
  RecordMeasurements: 'Save measurements to a customer profile.',
  ViewOrders: 'See orders across the shop.',
  EditOrders: 'Change order details.',
  CreateWalkIns: 'Enter an order for an in-person customer.',
  ReviewRequests: 'Accept or decline online requests.',
  ManageQuotes: 'Set prices and send quotations.',
  ApplyDiscounts: 'Reduce the quoted price.',
  CancelOrders: 'End an order before completion.',
  PrintOrders: 'Print order confirmations.',
  ViewAssignedWork: 'See garments assigned to you and their production details.',
  UpdateCutting: 'Update cutting on assigned garments.',
  UpdateSewing: 'Update sewing on assigned garments.',
  UpdateFinishing: 'Update finishing on assigned garments.',
  ManageAssignedFittings: 'Record fitting results for assigned garments.',
  ManageProduction: 'Update production stages across the shop.',
  ViewWorkshop: 'See production work across the shop.',
  AssignWork: 'Assign and reassign production tasks.',
  ManageFittings: 'Manage fitting appointments and results across the shop.',
  QualityChecks: 'Approve garments or return them for corrections.',
  MarkReady: 'Mark garments ready for collection.',
  SkipStages: 'Skip optional stages when prerequisites are met.',
  ViewBalances: 'See amounts paid and outstanding.',
  RecordPayments: 'Record a payment received manually.',
  CorrectPayments: 'Correct or reverse a manual entry.',
  PrintReceipts: 'Print a receipt for recorded payments.',
  ConfirmHandover: 'Confirm pickup or delivery to the customer.',
  ManageDelivery: 'Manage pickup and delivery arrangements.',
  ViewOperations: 'View operational summaries.',
  ViewFinancialReports: 'View business financial totals.',
  EditBusinessSettings: 'Update business preferences.',
  ViewSubscription: 'See plan details and renewal dates.',
};

const title = (name: string) => name.replace(/([a-z])([A-Z])/g, '$1 $2');
const list = (items: string[]) => items.map(title).join(', ') || 'None';

export default function StaffRoles({ access, refresh }: { access: Access; refresh: () => Promise<void> }) {
  const [selection, select] = useState('');
  const [saved, setSaved] = useState(false);
  const role = access.roles.find(item => 'role:' + item.name === selection);
  const member = access.members.find(item => 'member:' + item.id === selection);
  return <div className="d-grid gap-3" onChange={() => setSaved(false)}>
    {saved && <p role="status">Changes saved.</p>}
    <p>Business Owner has full access. Only the owner can change shared permissions and individual overrides.</p>
    <p>Assigned work, the business dashboard and subscriptions will become available in later stages.</p>
    <label>Manage access
      <select value={selection} onChange={e => select(e.target.value)}>
        <option value="">Create a role</option>
        <optgroup label="Shared roles">{access.roles.map(row =>
          <option key={row.name} value={'role:' + row.name}>{row.name}{row.disabled ? ' (inactive)' : ''}</option>)}</optgroup>
        <optgroup label="Individual access">{access.members.filter(row => row.roles.length > 0).map(row =>
          <option key={row.id} value={'member:' + row.id}>{row.name} ({row.staffId}) · {row.roles.join(', ')}</option>)}</optgroup>
      </select>
    </label>
    <Editor key={selection + access.version} access={access} member={member} role={role} refresh={async () => {
      await refresh();
      setSaved(true);
    }} />
  </div>;
}

function Editor({ access, member, role, refresh }: {
  access: Access; member?: Member; role?: Role; refresh: () => Promise<void>;
}) {
  const { api } = useAuth();
  const [name, setName] = useState(role?.name ?? '');
  const [roles, setRoles] = useState(member?.roles ?? []);
  const [permissions, setPermissions] = useState(member?.grants ?? role?.permissions ?? []);
  const [restrictions, setRestrictions] = useState(member?.restrictions ?? []);
  const [disabled, setDisabled] = useState(role?.disabled ?? false);
  const [replacement, setReplacement] = useState('');
  const [preview, setPreview] = useState<Preview>();
  const active = access.roles.filter(item => !item.disabled && item.name !== role?.name);
  const inherited = active.filter(row => roles.includes(row.name)).flatMap(row => row.permissions);
  const save = useMutation({
    mutationFn: async (confirmation?: string) => (await api.post<Preview>('/backoffice/staff/access', {
      version: access.version, name, permissions, restrictions, roles, member: member?.id, create: !member && !role,
      disabled, replacement: disabled ? replacement : null, confirmation,
    })).data,
    onSuccess: async (result, confirmation) => {
      if (!confirmation) return setPreview(result);
      setPreview(undefined);
      await refresh();
    },
  });

  function update(names: string[], include: boolean) {
    const next = new Set(permissions);
    if (include) {
      const selected = new Set(names);
      for (const name of selected) {
        next.add(name);
        for (const dependency of access.requires[name] ?? []) selected.add(dependency);
      }
    } else {
      const removed = new Set(names);
      for (const key of removed) {
        for (const action of next) if (access.requires[action]?.includes(key)) removed.add(action);
      }
      const affected = [...removed].filter(key => !names.includes(key));
      if (affected.length && !window.confirm('Also remove ' + list(affected) + '?')) return;
      for (const key of removed) next.delete(key);
    }
    setPermissions([...next]);
  }

  return <div className="d-grid gap-3">
    {save.isError && <p role="alert">{toProblem(save.error).title}</p>}
    {!preview ? <fieldset className="d-grid gap-3" disabled={save.isPending}>
      {member ? <>
        <legend>Access for {member.name}</legend>
        <div className="d-flex gap-3 flex-wrap">{active.filter(row =>
          (row.name === 'Learner') === (member.employmentType === 'Apprentice')).map(row =>
          <label key={row.name}><input type="checkbox" checked={roles.includes(row.name)}
            onChange={e => setRoles(e.target.checked ? [...roles, row.name] : roles.filter(value => value !== row.name))} /> {row.name}</label>)}</div>
        <p>Roles supply the default access. Grant adds a permission. Restrict blocks it even when another role grants it.</p>
      </> : <>
        <label>Role name<input value={name} maxLength={48} readOnly={!!role} onChange={e => setName(e.target.value)} /></label>
        {role && <label><input type="checkbox" checked={disabled} onChange={e => setDisabled(e.target.checked)} /> {role.custom ? 'Archive' : 'Disable'} this role</label>}
        {disabled && <label>Reassign staff and invitations to
          <select value={replacement} onChange={e => setReplacement(e.target.value)}>
            <option value="">Keep remaining roles only</option>
            {active.map(row => <option key={row.name}>{row.name}</option>)}
          </select></label>}
      </>}
      {!disabled && Object.entries(groups).map(([group, keys]) => <details key={group} className="card p-3">
        <summary className="fw-semibold">{group}</summary>
        <div className="d-flex gap-2 flex-wrap my-2">
          <button onClick={() => update(keys, true)}>Grant all</button>
          <button onClick={() => update(keys, false)}>Clear grants</button>
        </div>
        {keys.map(key => <div className="border-top py-2" key={key}>
          <div className="d-flex justify-content-between flex-wrap gap-2">
            <label><input type="checkbox" checked={permissions.includes(key)}
              onChange={e => update([key], e.target.checked)} /> {title(key)}</label>
            {member && <label><input type="checkbox" checked={restrictions.includes(key)} aria-label={'Restrict ' + title(key)}
              onChange={e => {
                if (e.target.checked && !window.confirm('Block ' + title(key) + ' and any dependent actions?')) return;
                setRestrictions(e.target.checked ? [...restrictions, key] : restrictions.filter(value => value !== key));
                if (e.target.checked) setPermissions(permissions.filter(value => value !== key));
              }} /> Restrict</label>}
          </div>
          <small className="d-block">{help[key]}</small>
          {inherited.includes(key) && <small>Included by role. </small>}
          {access.requires[key] && <small>Requires {list(access.requires[key])}.</small>}
        </div>)}
      </details>)}
      <button className="studio-primary" disabled={member ? !roles.length : !name.trim()} onClick={() => save.mutate(undefined)}>Preview changes</button>
    </fieldset> : <section className="card p-3 text-break">
      <h2>Review changes for {member?.name ?? name}</h2>
      {!member && <p>{disabled ? 'This role will become inactive.' : 'This role will be active.'}<br />
        Added: {list(preview.added)}<br />Removed: {list(preview.removed)}<br />Invitations reassigned: {preview.pendingCount}</p>}
      {preview.pendingCount > 0 && <p>Old invitation links will stop working. Share the new seven-day links from Invitations.</p>}
      <h3>Affected employees ({preview.changes.length})</h3>
      {preview.changes.map(({ before, after }) => <div key={before.id} className="border-top py-2">
        <strong>{after.name} ({after.staffId}) · {after.roles.join(', ')}</strong>
        <p>Gains: {list(after.effective.filter(key => !before.effective.includes(key)))}<br />
          Loses: {list(before.effective.filter(key => !after.effective.includes(key)))}<br />
          Effective access: {list(after.effective)}<br />Restrictions: {list(after.restrictions)}<br />
          Blocked grants: {list([...new Set([...after.grants, ...access.roles.filter(item => after.roles.includes(item.name))
            .flatMap(item => !member && item.name === name ? permissions : item.permissions)])].filter(key => !after.effective.includes(key)))}</p>
      </div>)}
      <div className="d-flex gap-2 flex-wrap">
        <button disabled={save.isPending} onClick={() => setPreview(undefined)}>Go back</button>
        <button className="studio-primary" disabled={save.isPending} onClick={() => save.mutate(preview.confirmation)}>Confirm changes</button>
      </div>
    </section>}
  </div>;
}
