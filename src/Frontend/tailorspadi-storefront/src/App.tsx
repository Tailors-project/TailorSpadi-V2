import { ShopHome, Catalog } from './pages/Catalog';
import { contactLink } from './pages/shopApi';
import { StyleDetail } from './pages/StyleDetail';
import { CartProvider, useCart } from './pages/CartProvider';
import { CartPage } from './pages/Cart';
import { CustomerAccount } from './pages/CustomerAccount';
import { customerDestination } from './pages/customerDestination';
import { Link, NavLink, Route, Routes, useLocation } from 'react-router-dom';
import {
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
        </div>
        <div className="header-links">
          <NavLink to={session ? '/customer' : '/customer/login'}>{session ? 'My account' : 'Sign in'}</NavLink>
          <NavLink className="cart-link" to="/cart">
            Cart{cart.data ? ' (' + cart.data.quantity + ')' : ''}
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
  return (
    <CartProvider>
      <a className="skip-link" href="#shop-main">
        Skip to content
      </a>
      <Header />
      <main id="shop-main" className="shop-main">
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
            <Route path="/customer" element={<CustomerAccount />} />
          </Route>
          <Route
            path="*"
            element={
              <section>
                <h1>Page not found</h1>
                <Link to="/">Return home</Link>
              </section>
            }
          />
        </Routes>
      </main>
      <ShopFooter />
    </CartProvider>
  );
}
function PlatformLanding() {
  return (
    <>
      <header className="site-header py-3">
        <nav className="container" aria-label="Main navigation">
          <span className="fs-4 fw-semibold text-white">TailorSpadi</span>
        </nav>
      </header>
      <main className="container py-5">
        <section className="placeholder-card p-4 p-md-5">
          <p className="eyebrow">Made to measure. Made for you.</p>
          <h1 className="display-5 fw-semibold">A home for great tailoring.</h1>
          <p className="lead mt-3">
            Tailors run their business on TailorSpadi. Customers find them at their own address.
          </p>
          <p className="mb-0">
            <a className="btn btn-primary me-2" href="/register">
              Start your business
            </a>
            <a className="btn btn-outline-secondary" href="/login">
              Sign in
            </a>
          </p>
        </section>
      </main>
    </>
  );
}

export function App() {
  if (isPlatformHost(window.location.hostname)) {
    return <PlatformLanding />;
  }
  return (
    <AuthProvider paths={PATHS}>
      <TenantProvider>
        <TenantGate>
          <Shell />
        </TenantGate>
      </TenantProvider>
    </AuthProvider>
  );
}
