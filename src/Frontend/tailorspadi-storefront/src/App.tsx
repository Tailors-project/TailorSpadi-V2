import { PlatformGate } from 'tailorspadi-shared';
import { useLayoutEffect, useRef } from 'react';
import { PublicSupport } from './pages/PublicSupport';
import { PlatformLanding } from './pages/PlatformLanding';
import { ShopHome, Catalog } from './pages/Catalog';
import { contactLink } from './pages/shopApi';
import { StyleDetail } from './pages/StyleDetail';
import { CartProvider, useCart } from './pages/CartProvider';
import { CartPage } from './pages/Cart';
import { CustomerAccount } from './pages/CustomerAccount';
import { customerDestination } from './pages/customerDestination';
import { Link, NavLink, Route, Routes, useLocation, useNavigationType } from 'react-router-dom';
import {
  Orders,
  NotificationLink,
  Notifications,
  isPlatformHost,
  AuthProvider,
  RedirectIfAuthenticated,
  RequireAuth,
  TenantGate,
  TenantProvider,
  useAuth,
  useTenant,
} from 'tailorspadi-shared';
import { CustomerLoginPage, RegisterCustomerPage } from './pages/CustomerAuth';

const PATHS = { refresh: '/auth/refresh', login: '/auth/login', logout: '/auth/logout' };

function Header() {
  const tenant = useTenant();
  const { session } = useAuth();
  const { cart } = useCart();
  const contact = contactLink(tenant.whatsApp, tenant.phone);
  return (
    <header className="shop-header">
      <nav aria-label="Main navigation">
        <Link className="wordmark" to="/">
          {tenant.logoUrl && <img src={tenant.logoUrl} alt="" />}
          {tenant.name}
        </Link>
        <div className="shop-sections">
          <NavLink to="/" end>Home</NavLink>
          <NavLink to="/styles">Styles</NavLink>
          {contact && <a href="#shop-contact">Contact</a>}
          {session && <NotificationLink />}
        </div>
        <div className="header-links">
          <NavLink to={session ? '/customer' : '/customer/login'}>{session ? 'My account' : 'Sign in'}</NavLink>
          <NavLink className="cart-link" to="/cart" aria-label={cart.data ? `Cart (${cart.data.quantity})` : 'Cart'}>
            Cart {cart.data && <span className="cart-count" aria-hidden="true">{cart.data.quantity}</span>}
          </NavLink>
        </div>
      </nav>
    </header>
  );
}

function ShopFooter() {
  const tenant = useTenant();
  const contact = contactLink(tenant.whatsApp, tenant.phone);
  const location = [...new Set([tenant.city, tenant.state, tenant.country]
    .map(part => part?.trim()).filter(Boolean))].join(', ');
  return (
    <footer className="shop-footer" id="shop-contact" tabIndex={-1}>
      <div className="footer-identity">
        <strong>{tenant.name}</strong>
        {location && <address>{location}</address>}
      </div>
      {contact && (
        <a className="footer-contact" href={contact}>
          {contact.startsWith('tel:') ? 'Call the tailor' : 'Message on WhatsApp'}
          <span aria-hidden="true">↗</span>
        </a>
      )}
    </footer>
  );
}

function Shell() {
  const location = useLocation();
  const navigation = useNavigationType();
  const previousPath = useRef(location.pathname);
  useLayoutEffect(() => {
    const changed = previousPath.current !== location.pathname;
    previousPath.current = location.pathname;
    if (!changed || navigation === 'POP' || location.hash || new URLSearchParams(location.search).has('item')) return;
    document.getElementById('shop-main')?.focus({ preventScroll: true });
    window.scrollTo(0, 0);
  }, [location, navigation]);
  return (
    <CartProvider>
      <a className="skip-link" href="#shop-main">
        Skip to content
      </a>
      <Header />
      <main tabIndex={-1} id="shop-main" className="shop-main">
        <Routes>
          <Route path="/" element={<ShopHome />} />
          <Route path="/styles" element={<Catalog />} />
          <Route path="/styles/:slug" element={<StyleDetail />} />
          <Route path="/cart" element={<CartPage />} />
          <Route path="/cart/review" element={<CartPage review />} />
          <Route
            element={
              <RedirectIfAuthenticated scope="tenant" to={customerDestination(location.search)} />
            }
          >
            <Route path="/register-customer" element={<RegisterCustomerPage />} />
            <Route path="/customer/login" element={<CustomerLoginPage />} />
          </Route>
          <Route
            element={
              <RequireAuth
                scope="tenant"
                roles={['Customer', 'TenantOwner', 'TenantManager', 'TenantStaff']}
                loginPath="/customer/login"
              />
            }
          >
            <Route path="/customer/orders/designs/:id?" element={<Orders designs />} />
            <Route path="/customer/notifications" element={<Notifications />} />
            <Route path="/customer/orders/:id/documents" element={<Orders documents />} />
            <Route path="/customer/orders/:id?" element={<Orders />} />
            <Route path="/customer" element={<CustomerAccount />} />
          </Route>
          <Route
            path="*"
            element={
              <section className="empty-state">
                <h1>Page not found</h1>
                <p>This link may be out of date. Return to the shop to find a style.</p>
                <Link className="solid-action" to="/">Return home</Link>
              </section>
            }
          />
        </Routes>
      </main>
      <ShopFooter />
    </CartProvider>
  );
}
export function App() {
  const { pathname, hash } = useLocation();
  if (pathname === '/support' || pathname === '/support/') return <PlatformGate><PublicSupport key={hash} /></PlatformGate>;
  if (isPlatformHost(window.location.hostname)) {
    return <PlatformGate><PlatformLanding /></PlatformGate>;
  }
  return (
    <PlatformGate><AuthProvider paths={PATHS}>
      <TenantProvider>
        <TenantGate>
          <Shell />
        </TenantGate>
      </TenantProvider>
    </AuthProvider></PlatformGate>
  );
}
