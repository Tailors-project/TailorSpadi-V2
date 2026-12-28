import { lazy, Suspense, useState } from 'react';
import { Link, Route, Routes, useLocation } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useMeasurementSettings, Orders, ProblemAlert, toProblem, useAuth, useTenant, type SessionInfo } from 'tailorspadi-shared';
import { CatalogList, NewStyle } from '../catalog/CatalogList';

import { StyleEditor } from '../catalog/StyleEditor';
import { StudioSidebar } from './StudioSidebar';
import { Notifications } from 'tailorspadi-shared';
import '../studio.css';

const Categories = lazy(async () => ({ default: (await import('../catalog/Categories')).Categories }));
const PaymentDashboard = lazy(() => import('./PaymentDashboard'));
const Reports = lazy(() => import('./Reports'));
const BusinessActivity = lazy(() => import('./BusinessActivity'));
const Staff = lazy(() => import('./Staff'));
const Membership = lazy(() => import('./Membership'));
const Workshop = lazy(() => import('./Workshop'));
const Customers = lazy(async () => ({ default: (await import('./Customers')).Customers }));
const CustomerDetail = lazy(async () => ({ default: (await import('./Customers')).CustomerDetail }));
const MeasurementSettingsPage = lazy(() => import('./MeasurementSettingsPage'));
const WalkInOrder = lazy(() => import('./WalkInOrder'));

/** Platform host home for a signed-in owner: their businesses and any unfinished setup. */
export function PlatformHome() {
  const { hash } = useLocation();
  const invite = /^#invite=[a-f0-9-]{36}$/i.test(hash) ? hash.slice(8) : '';
  const { api, session, logout } = useAuth();
  const me = useQuery({
    queryKey: ['me', session?.user.id],
    queryFn: async () => (await api.get<SessionInfo>('/auth/me')).data,
    staleTime: 0,
  });
  const info = me.data ?? session;
  const canCreateBusiness = info?.canCreateBusiness ?? !info?.businesses.some((business) => business.role === 'TenantOwner');

  return (
    <section className="business-hub" aria-labelledby="business-hub-heading">
      <header className="hub-heading">
        <h1 id="business-hub-heading">Hello, {info?.user.firstName}</h1>
        <button className="hub-signout" onClick={() => void logout()}>Sign out</button>
      </header>
      <Suspense fallback={<p role="status">Loading membership…</p>}>
        <Membership key={invite} invite={invite} unavailable={!!info && !canCreateBusiness && !info.businesses.length} />
      </Suspense>
      {info?.businesses.map((business) => (
        <article className="hub-card" key={business.subdomain}>
          <span className="hub-monogram" aria-hidden="true">{Array.from(business.name.trim())[0]}</span>
          <div className="hub-identity">
            <p className="hub-label">{business.role === 'TenantOwner' ? 'Your business' : 'Team workspace'}</p>
            <h2>{business.name}</h2>
          </div>
          <div className="hub-actions">
            <a className="hub-primary" href={business.backofficeUrl}>Open backoffice <span aria-hidden="true">→</span></a>
            <a className="hub-secondary" href={business.websiteUrl}>View storefront</a>
          </div>
          <p className="hub-note">Use your TailorSpadi email and password to sign in at your backoffice.</p>
        </article>
      ))}
      {info && !invite && canCreateBusiness && (
        <div className="hub-card hub-setup">
          <h2>{info.hasDraft ? 'Finish setting up your business' : 'Set up your business'}</h2>
          <Link className="hub-primary" to="/onboarding">{info.hasDraft ? 'Continue setup' : 'Get started'} <span aria-hidden="true">→</span></Link>
        </div>
      )}
    </section>
  );
}

/** Tenant host backoffice landing for owners, managers and staff. */
function WorkspaceHome() {
  const settings = useMeasurementSettings();
  const { api, session } = useAuth();
  const tenant = useTenant();
  const [error, setError] = useState<string | null>(null);
  const queryClient = useQueryClient();
  const isOwner = session?.role === 'TenantOwner';

  const workshop = useQuery({
    queryKey: ['orders', session?.user.id, 'workshop', ''],
    queryFn: async ({ signal }) => (await api.get<{ urgentOrders: number; reminders: Record<string, number> }>(
      '/backoffice/orders/workshop', { signal })).data,
    enabled: isOwner, staleTime: 0,
  });

  async function replaceLogo(file: File | undefined) {
    if (!file) { return; }
    setError(null);
    try {
      const form = new FormData();
      form.append('file', file);
      const response = await api.post<{ logoUrl: string }>('/tenant/logo', form, { headers: { 'Content-Type': undefined } });
      queryClient.setQueryData(['tenant-current'], { ...tenant, logoUrl: response.data.logoUrl });
    } catch (caught) {
      const problem = toProblem(caught);
      setError(problem.code === 'invalid_image' ? 'Use a PNG, JPEG or WebP image.' : problem.title);
    }
  }

  return (
    <section className="workspace-home">
      <header>
        <p>{tenant.name}</p>
        <h1>Your workspace</h1>
      </header>
      {isOwner && <nav aria-label="Shop management" className="workspace-tasks">
        {settings.data?.reviewNeeded && <Link to="/backoffice/measurements">
          <strong>Review measurement settings</strong>
          <span>Check your units, starter templates and existing fabric arrangements.</span>
        </Link>}
        <Link to="/backoffice/orders">
          <strong>Orders</strong>
          <span>Review requests and create walk-in orders</span>
        </Link>
        <Link to="/backoffice/workshop">
          <strong>Workshop</strong>
          {workshop.data ? <span>{workshop.data.urgentOrders} urgent orders · {workshop.data.reminders.Overdue ?? 0} overdue · {workshop.data.reminders.Today ?? 0} due today</span>
            : <span>Track production and alterations</span>}
        </Link>
        <Link to="/backoffice/payments">
          <strong>Payments</strong>
          <span>Review balances and manage tracking</span>
        </Link>
        <Link to="/backoffice/reports">
          <strong>Reports</strong>
          <span>Review order totals and download summaries</span>
        </Link>
        <Link to="/backoffice/styles">
          <strong>Open catalog</strong>
          <span>Manage styles, photos and pricing</span>
        </Link>
        <Link to="/backoffice/categories">
          <strong>Manage categories</strong>
          <span>Organize your collection</span>
        </Link>
        <Link to="/backoffice/customers">
          <strong>Manage customers</strong>
          <span>Find shop members and walk-ins</span>
        </Link>
      </nav>}
      {(tenant.logoUrl || isOwner) && <section className="workspace-logo">
        <h2>Shop logo</h2>
        {tenant.logoUrl && <img src={tenant.logoUrl} alt={tenant.name + ' logo'} />}
        {isOwner && (
          <div>
            <ProblemAlert message={error} />
            <label htmlFor="logo" className="form-label">{tenant.logoUrl ? 'Replace logo' : 'Upload logo'}</label>
            <input id="logo" type="file" accept="image/png,image/jpeg,image/webp" className="form-control"
              aria-describedby="logo-help" onChange={(event) => void replaceLogo(event.target.files?.[0])} />
            <small id="logo-help">PNG, JPEG or WebP. Selecting a file updates your logo immediately.</small>
          </div>
        )}
      </section>}
    </section>
  );
}

export function TenantBackoffice() {
  const { api, session } = useAuth();
  const owner = session?.role === 'TenantOwner';
  const access = useQuery({
    queryKey: ['staff-access', session?.tenant?.subdomain, session?.user.id],
    queryFn: async ({ signal }) => (await api.get<import('./StaffRoles').Access>('/backoffice/staff/access', { signal })).data,
    staleTime: 0, gcTime: 0, refetchInterval: owner ? false : 10000, retry: false,
  });
  const rights = access.isError ? undefined : access.data;
  const canViewStaff = owner || !!rights?.actions.includes('ViewStaff');
  return <div className="studio">
    <a className="studio-skip" href="#workspace-content">Skip to workspace</a>
    <StudioSidebar canViewStaff={canViewStaff} />
    <main className="studio-content" id="workspace-content" tabIndex={-1}>
    <Routes>
      <Route index element={<WorkspaceHome />} />
      <Route path="notifications" element={<Notifications management />} />
      <Route path="staff" element={access.isPending ? <p role="status">Checking access...</p> :
        access.isError ? <button onClick={() => void access.refetch()}>Retry loading access</button> :
        canViewStaff && rights ? <Suspense fallback={<p role="status">Loading staff...</p>}>
          <Staff access={rights} reload={async () => { await access.refetch(); }} />
        </Suspense> : <p role="alert">You no longer have permission to view staff.</p>} />
      {owner && <>
        <Route path="activity" element={<Suspense fallback={<p role="status">Loading activity…</p>}><BusinessActivity /></Suspense>} />
        <Route path="measurements" element={<Suspense fallback={<p role="status">Loading measurements...</p>}><MeasurementSettingsPage /></Suspense>} />
        <Route path="orders/new" element={
          <Suspense fallback={<p role="status">Loading walk-in form...</p>}>
            <WalkInOrder />
          </Suspense>
        } />
        <Route path="orders/designs/:id?" element={<Orders management designs />} />
        <Route path="orders/:id/documents" element={<Orders management documents />} />
        <Route path="orders/:id?" element={<Orders management />} />
        <Route path="styles" element={<CatalogList />} />
        <Route path="styles/create" element={<NewStyle />} />
        <Route path="styles/:id/edit" element={<StyleEditor />} />
        <Route path="styles/:id" element={<StyleEditor />} />
        <Route path="categories" element={<Suspense fallback={<p role="status">Loading categories…</p>}><Categories /></Suspense>} />
        <Route path="reports" element={<Suspense fallback={<p role="status">Loading reports…</p>}><Reports /></Suspense>} />
        <Route path="payments" element={<Suspense fallback={<p role="status">Loading payments…</p>}><PaymentDashboard /></Suspense>} />
        <Route path="workshop" element={<Suspense fallback={<p role="status">Loading workshop…</p>}><Workshop /></Suspense>} />
        <Route path="customers" element={<Suspense fallback={<p role="status">Loading customers...</p>}><Customers /></Suspense>} />
        <Route path="customers/:kind/:id" element={<Suspense fallback={<p role="status">Loading customer...</p>}><CustomerDetail /></Suspense>} />
      </>}
      <Route path="*" element={<section><h1>Page unavailable</h1><Link className="page-action page-back" to="/backoffice">Return to workspace</Link></section>} />
    </Routes>
    </main>
  </div>;
}
