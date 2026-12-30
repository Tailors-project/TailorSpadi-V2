import { Subscriptions } from './Subscriptions';
import { Plans } from './Plans';
import { Accounts, AcceptInvitation } from './Accounts';
import { PlatformSettings } from './PlatformSettings';
import { Audit, BusinessProfile, Dashboard, Directory, type Overview } from './Directory';
import { PlatformCategories } from './PlatformCategories';
import { GalleryManager } from './GalleryManager';
import { StyleForm, Support } from 'tailorspadi-shared';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link, Route, Routes, useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import {
  AuthProvider, ProblemAlert, RedirectIfAuthenticated, RequireAuth, TextField, toProblem, useAuth,
} from 'tailorspadi-shared';

const PATHS = { refresh: '/admin/auth/refresh', login: '/admin/auth/login', logout: '/admin/auth/logout' };

interface LoginForm { email: string; password: string }

function AdminLogin() {
  const { login } = useAuth();
  const navigate = useNavigate();
  const [error, setError] = useState<string | null>(null);
  const { register, handleSubmit, formState: { errors, isSubmitting } } = useForm<LoginForm>();

  const onSubmit = handleSubmit(async (values) => {
    setError(null);
    try {
      await login(values);
      navigate('/admin', { replace: true });
    } catch (caught) {
      setError(toProblem(caught).title);
    }
  });

  return (
    <StyleForm>
      <p className="eyebrow">Platform administration</p>
      <h1>Administrator sign in</h1>
      <form onSubmit={onSubmit} noValidate className="mt-3">
        <ProblemAlert message={error} />
        <TextField<LoginForm> name="email" label="Email" type="email" autoComplete="username" register={register} errors={errors} options={{ required: 'Enter your email' }} />
        <TextField<LoginForm> name="password" label="Password" type="password" autoComplete="current-password" register={register} errors={errors} options={{ required: 'Enter your password' }} />
        <button className="btn btn-primary" disabled={isSubmitting}>{isSubmitting ? 'Signing in...' : 'Sign in'}</button>
      </form>
      <a href="/support">Get help</a>
    </StyleForm>
  );
}

function AdminPage() {
  const { api, logout, session } = useAuth();
  const summary = useQuery({
    queryKey: ['admin-overview', session?.user.id], staleTime: 0, gcTime: 0, retry: false, refetchInterval: 60000,
    queryFn: async ({ signal }) => (await api.get<Overview>('/admin/overview', { signal })).data,
  });
  const data = summary.data;
  const superAdmin = data?.role === 'Super';
  const storage = useQuery({
    queryKey: ['/admin/settings', 'storage'], enabled: superAdmin, refetchInterval: 60000, gcTime: 0,
    queryFn: async () => (await api.get<{ issues: { businessName: string; missingImages: string[] }[] }>('/admin/settings/storage')).data,
  });
  const managePlans = superAdmin || data?.role === 'Subscription';
  return <section className="placeholder-card p-3 p-md-5 admin-console">
    <div className="admin-fields">
      <span className="me-auto">{session?.user.email}{data && ' / ' + data.role + ' Admin'}</span>
      <button className="btn btn-outline-secondary" onClick={() => void logout()}>Sign out</button>
    </div>
    {summary.error ? <ProblemAlert message={toProblem(summary.error).title} /> : !data ? <p>Loading administration...</p> : <>
      <nav className="admin-fields" aria-label="Management">
        <Link to="/admin">Dashboard</Link>
        <Link to="/admin/audit">Audit history</Link>
        <Link to="/admin/businesses">Business directory</Link>
        {managePlans && <Link to="/admin/subscriptions">Subscription payments</Link>}
        {managePlans && <Link to="/admin/plans">Subscription plans</Link>}
        {data.support && <Link to="/admin/support">Support requests ({data.support.pending})</Link>}
        {superAdmin && <Link to="/admin/settings">Platform settings</Link>}
        {superAdmin && <>
          <Link to="/admin/accounts">Administrators</Link>
          <Link to="/admin/categories">Manage style categories</Link>
          <Link to="/admin/style-gallery">Manage style gallery</Link>
        </>}
      </nav>
      {superAdmin && !!storage.data?.issues.length && <p role="alert" className="alert alert-warning">
        Files unavailable for {storage.data.issues.length} businesses. <Link to="/admin/settings">Review storage</Link>
      </p>}
      <Routes>
        <Route index element={<Dashboard data={data} />} />
        <Route path="businesses" element={<Directory />} />
        {superAdmin && <Route path="settings" element={<PlatformSettings />} />}
        <Route path="audit" element={<Audit role={data.role} />} />
        <Route path="businesses/:id" element={<BusinessProfile superAdmin={superAdmin} controls={superAdmin || data.role === 'Operations'} support={!!data.support} billing={managePlans} />} />
        {managePlans && <Route path="subscriptions" element={<Subscriptions />} />}
        {managePlans && <Route path="plans" element={<Plans />} />}
        {data.support && <Route path="support" element={<Support admin />} />}
        {superAdmin && <>
          <Route path="accounts" element={<Accounts />} />
          <Route path="categories" element={<PlatformCategories />} />
          <Route path="style-gallery" element={<GalleryManager />} />
        </>}
        <Route path="*" element={<p role="alert">This page is unavailable.</p>} />
      </Routes>
    </>}
  </section>;
}

export function App() {
  return (
    <AuthProvider paths={PATHS}>
      <header className="site-header py-3">
        <nav className="container" aria-label="Administration navigation">
          <Link className="fs-4 fw-semibold" to="/admin">TailorSpadi Admin</Link>
        </nav>
      </header>
      <main className="container py-5">
        <Routes>
          <Route path="/admin/accept" element={<AcceptInvitation />} />
          <Route element={<RedirectIfAuthenticated scope="admin" to="/admin" />}>
            <Route path="/admin/login" element={<AdminLogin />} />
          </Route>
          <Route element={<RequireAuth scope="admin" roles={['PlatformAdmin']} loginPath="/admin/login" />}>
            <Route path="/" element={<AdminPage />} />
            <Route path="/admin/*" element={<AdminPage />} />
          </Route>
          <Route path="*" element={<section><h1>Page not found</h1><Link className="page-action page-back" to="/admin">Return to administration</Link></section>} />
        </Routes>
      </main>
    </AuthProvider>
  );
}
