import { PlatformGate } from 'tailorspadi-shared';
import { Link, Navigate, Route, Routes, useLocation, useMatch } from 'react-router-dom';
import {
  AuthProvider, RedirectIfAuthenticated, RequireAuth, TenantGate, TenantProvider, isPlatformHost, useTenant,
} from 'tailorspadi-shared';
import { ForgotPasswordPage, LoginPage, RegisterPage, ResetPasswordPage } from './pages/AuthPages';
import { OnboardingPage } from './pages/Onboarding';
import { PlatformHome, TenantBackoffice } from './pages/Workspaces';

const PATHS = { refresh: '/auth/refresh', login: '/auth/login', logout: '/auth/logout' };

function NotFound() {
  return <section><h1>Page not found</h1><Link className="page-action page-back" to="/">Return home</Link></section>;
}

function PlatformRoutes() {
  const { hash } = useLocation();
  const invitation = /^#invite=[a-f0-9-]{36}$/i.test(hash) ? hash : '';
  return (
    <Routes>
      <Route element={<RedirectIfAuthenticated scope="platform" to={'/businesses' + invitation} />}>
        <Route path="/register" element={<RegisterPage />} />
        <Route path="/login" element={<LoginPage />} />
      </Route>
      <Route path="/forgot-password" element={<ForgotPasswordPage />} />
      <Route path="/reset-password" element={<ResetPasswordPage />} />
      <Route element={<RequireAuth scope="platform" loginPath={'/login' + invitation} />}>
        <Route path="/businesses" element={<PlatformHome />} />
        <Route path="/onboarding" element={<OnboardingPage />} />
      </Route>
      <Route path="*" element={<NotFound />} />
    </Routes>
  );
}

function TenantLogin() {
  return <LoginPage tenantName={useTenant().name} />;
}

function TenantRoutes() {
  return (
    <TenantGate>
      <Routes>
        <Route element={<RedirectIfAuthenticated scope="tenant" to="/backoffice" />}>
          <Route path="/login" element={<TenantLogin />} />
        </Route>
        <Route path="/forgot-password" element={<ForgotPasswordPage />} />
        <Route path="/reset-password" element={<ResetPasswordPage />} />
        <Route element={<RequireAuth scope="tenant" roles={['TenantOwner', 'TenantManager', 'TenantStaff']} loginPath="/login" />}>
          <Route path="/backoffice/*" element={<TenantBackoffice />} />
        </Route>
        <Route path="/" element={<Navigate to="/backoffice" replace />} />
        <Route path="*" element={<NotFound />} />
      </Routes>
    </TenantGate>
  );
}

function TenantShell() {
  const tenant = useTenant();
  const workspace = useMatch("/backoffice/*");
  if (workspace) return <div className="tenant-business"><TenantRoutes /></div>;
  return (
    <div className="tenant-business">
      <header className="site-header py-3">
        <nav className="container" aria-label="Business navigation">
          <Link className="tenant-brand d-inline-flex align-items-center gap-3 fs-4 fw-semibold" to="/backoffice">
            {tenant.logoUrl && <img src={tenant.logoUrl} alt={`${tenant.name} logo`} className="tenant-logo" />}
            <span>{tenant.name}</span>
          </Link>
        </nav>
      </header>
      <main className="container py-5"><TenantRoutes /></main>
    </div>
  );
}

export function App() {
  const platform = isPlatformHost(window.location.hostname);
  return (
    <PlatformGate><AuthProvider paths={PATHS}>
      {platform ? <>
      <header className="site-header py-3">
        <nav className="container" aria-label="Business navigation">
          <span className="fs-4 fw-semibold text-white">TailorSpadi Business</span>
        </nav>
      </header>
      <main className="container py-5">
        <PlatformRoutes />
      </main>
      </> : <TenantProvider><TenantGate><TenantShell /></TenantGate></TenantProvider>}
    </AuthProvider></PlatformGate>
  );
}
