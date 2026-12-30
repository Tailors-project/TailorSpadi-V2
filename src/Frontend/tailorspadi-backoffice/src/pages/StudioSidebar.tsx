import { useEffect, useRef, useState } from 'react';
import { Link, NavLink, useLocation } from 'react-router-dom';
import { useAuth, useTenant, NotificationLink, useBusinessAccess } from 'tailorspadi-shared';
import { shopHref } from '../catalog/catalog';

export function canOpen(path: string, can: (...actions: string[]) => boolean) {
  path = path.toLowerCase().replace(/\/+$/, '');
  const section = path.split('/')[2];
  switch (section) {
    case undefined: case '': return true;
    case 'staff': return can('ViewStaff', 'MyTraining', 'SuperviseLearners');
    case 'measurements': return can('EditBusinessSettings');
    case 'customers': return can('ViewCustomers');
    case 'orders':
      if (path === '/backoffice/orders/new') return can('CreateWalkIns') && can('ViewCustomers');
      if (path.endsWith('/documents')) return can('PrintOrders') && can('ViewCustomers');
      return can('ViewOrders');
    case 'notifications': case 'tasks': return can('ViewAssignedWork', 'AssignWork');
    case 'workshop': return can('ViewWorkshop');
    case 'payments': return can('ViewFinancialReports', 'EditBusinessSettings');
    case 'subscription': return can('ViewSubscription');
    case 'reports': return can('ViewOperations', 'ViewFinancialReports');
    case 'styles': case 'categories': return can('ManageCatalog');
    default: return can();
  }
}

const pages = [
  { label: 'Workspace', path: '/backoffice', icon: 'M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h7v7h-7z' },
  { label: 'Measurements', path: '/backoffice/measurements', icon: 'M3 6h18v12H3z M7 6v5 M11 6v3 M15 6v5 M19 6v3' },
  { label: 'Orders', path: '/backoffice/orders', icon: 'M5 4h14v17H5z M9 2h6v4H9z M9 11h6 M9 16h4' },
  { label: 'My Tasks', path: '/backoffice/tasks', icon: 'M4 4h16v16H4z M8 12l3 3 5-6' },
  { label: 'Workshop', path: '/backoffice/workshop', icon: 'M4 5h16v15H4z M4 10h16 M9 10v10 M15 10v10' },
  { label: 'Payments', path: '/backoffice/payments', icon: 'M2 5h20v14H2z M6 9h1 M17 15h1 M15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0' },
  { label: 'Reports', path: '/backoffice/reports', icon: 'M3 3v18h18 M8 17v-5 M13 17V7 M18 17V4' },
  { label: 'Subscription', path: '/backoffice/subscription', icon: 'M2 5h20v14H2z M2 10h20 M6 15h5' },
  { label: 'Business settings', path: '/backoffice/settings', icon: 'M4 6h16M4 12h16M4 18h16M8 3v6M16 9v6M9 15v6' },
  { label: 'Help & Support', path: '/backoffice/support', icon: 'M3 4h18v13H8l-5 4z M8 9h8 M8 13h4' },
  { label: 'Activity', path: '/backoffice/activity', icon: 'M3 12a9 9 0 1 0 3-6.7L3 8 M3 3v5h5 M12 7v5l3 2' },
  { label: 'Staff', path: '/backoffice/staff', icon: 'M2 21v-2a6 6 0 0 1 12 0v2 M12 7a4 4 0 1 1-8 0 4 4 0 1 1 8 0 M16 4a4 4 0 0 1 0 7 M17 14q5 1 5 7' },
  { label: 'Catalog', path: '/backoffice/styles', icon: 'M4 4h6c2 0 2 1 2 2 0-1 1-2 3-2h5v15h-6l-2 1-2-1H4z M12 6v14' },
  { label: 'Categories', path: '/backoffice/categories', icon: 'M3 4h8l10 10-7 7L3 10z M7 7h.1' },
  { label: 'Customers', path: '/backoffice/customers', icon: 'M16 20v-2a5 5 0 0 0-5-5H9a5 5 0 0 0-5 5v2 M14 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0z M17 4a4 4 0 0 1 0 7 M18 14a5 5 0 0 1 3 5' },
];

function Icon({ path }: { path: string }) {
  return <svg aria-hidden="true" width="19" height="19" viewBox="0 0 24 24" fill="none"
    stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round"><path d={path} /></svg>;
}

export function StudioSidebar() {
  const can = useBusinessAccess();
  const tenant = useTenant();
  const { logout } = useAuth();
  const [open, setOpen] = useState(false);
  const toggle = useRef<HTMLButtonElement>(null);
  const { pathname } = useLocation();
  const previousPath = useRef(pathname);
  useEffect(() => {
    if (previousPath.current === pathname) return;
    previousPath.current = pathname;
    setOpen(false);
    document.getElementById('workspace-content')?.focus();
  }, [pathname]);

  return <aside className="studio-sidebar site-header" onKeyDown={event => {
    if (event.key === 'Escape' && open) { setOpen(false); toggle.current?.focus(); }
  }}>
    <div className="studio-sidebar-top">
      <Link className="studio-brand" to="/backoffice">
        {tenant.logoUrl ? <img src={tenant.logoUrl} alt="" /> : <span aria-hidden="true">{tenant.name.charAt(0)}</span>}
        <strong>{tenant.name}</strong>
      </Link>
      <button className="studio-menu" ref={toggle} type="button" aria-expanded={open} aria-controls="studio-links"
        onClick={() => setOpen(!open)}><Icon path="M3 6h18 M3 12h18 M3 18h18" /> Menu</button>
    </div>
    <nav id="studio-links" className={'studio-links' + (open ? ' is-open' : '')} aria-label="Workspace navigation">
      {pages.filter(item => canOpen(item.path, can)).map(page =>
        <NavLink key={page.path} to={page.path} end={page.path === '/backoffice'} onClick={() => { if (open) { setOpen(false); document.getElementById('workspace-content')?.focus(); } }}>
          <Icon path={page.icon} />{page.label}
        </NavLink>)}
      {can('ViewAssignedWork', 'AssignWork') && <NotificationLink management />}
      {can('ViewStyles') && !can('ManageCatalog') && <a href={shopHref('/styles')}>Styles and prices</a>}
      <div className="studio-utilities">
        <a href={shopHref('/')}><Icon path="M14 3h7v7 M21 3l-11 11 M10 5H4v15h15v-6" />View shop</a>
        <button type="button" onClick={() => void logout()}><Icon path="M9 4H4v16h5 M10 12h11 M17 8l4 4-4 4" />Sign out</button>
      </div>
    </nav>
  </aside>;
}
