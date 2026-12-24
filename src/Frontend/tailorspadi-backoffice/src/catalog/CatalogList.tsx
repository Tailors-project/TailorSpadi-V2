import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query';
import { useAuth, type CatalogPage, type ManagedStyle } from 'tailorspadi-shared';
import { formatPrice, problemText, statusNames, stylesPath } from './catalog';
import { ProtectedPhoto } from './ProtectedPhoto';

export function CatalogList() {
  const { api } = useAuth();
  const navigate = useNavigate();
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState('');
  const [page, setPage] = useState(1);
  const pageSize = 15;
  const catalog = useQuery({
    queryKey: ['backoffice', 'styles', { search, status, page }],
    queryFn: async ({ signal }) =>
      (
        await api.get<CatalogPage<ManagedStyle>>(stylesPath, {
          params: { search, status: status || undefined, page, pageSize },
          signal,
        })
      ).data,
    placeholderData: keepPreviousData,
  });
  const create = useMutation({
    mutationFn: async () => (await api.post<ManagedStyle>(stylesPath)).data,
    onSuccess: (style) => navigate('/backoffice/styles/' + style.id + '/edit'),
  });
  const data = catalog.data;
  return (
    <>
      <header className="studio-heading">
        <div>
          <h1>Style catalog</h1>
          <p>Manage the garments your customers can browse.</p>
        </div>
        <button className="studio-primary" disabled={create.isPending} onClick={() => create.mutate()}>
          {create.isPending ? 'Creating…' : 'New style'}
        </button>
      </header>
      {create.isError && (
        <p className="studio-error" role="alert">
          {problemText(create.error)}
        </p>
      )}
      <div className="studio-filterbar">
        <label>
          Search styles
          <input
            type="search"
            value={search}
            placeholder="Search by style name"
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
          />
        </label>
        <label>
          Publication status
          <select
            value={status}
            onChange={(e) => {
              setStatus(e.target.value);
              setPage(1);
            }}
          >
            <option value="">All statuses</option>
            {Object.entries(statusNames).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </label>
      </div>
      {catalog.isError && (
        <p role="alert">
          {problemText(catalog.error)} <button onClick={() => void catalog.refetch()}>Retry</button>
        </p>
      )}
      {catalog.isLoading && <p role="status">Loading catalog…</p>}
      {data && (
        <section className="studio-list" aria-label="Catalog results" aria-busy={catalog.isFetching}>
          {data.items.length === 0 ? (
            <div className="studio-empty">
              {!search && !status && <span className="catalog-empty-mark" aria-hidden="true">
                <svg width="32" height="32" viewBox="0 0 32 32" fill="none" stroke="currentColor" strokeWidth="1.6"
                  strokeLinecap="round" strokeLinejoin="round"><path d="M13 9a3 3 0 1 1 5 2.3c-1.3 1-2 1.5-2 3.2l12 7.1a1.4 1.4 0 0 1-.7 2.6H4.7a1.4 1.4 0 0 1-.7-2.6l12-7.1" /></svg>
              </span>}
              <h2>{search || status ? 'No matching styles' : 'Your catalog is ready for its first style'}</h2>
              {search || status ? (
                <button
                  onClick={() => {
                    setSearch('');
                    setStatus('');
                    setPage(1);
                  }}
                >
                  Clear filters
                </button>
              ) : (
                <p>
                  Add a garment as a private draft. You can return to finish and publish it whenever you are
                  ready.
                </p>
              )}
            </div>
          ) : (
            <>
              <div className="studio-list-head" aria-hidden="true">
                <span>Style</span>
                <span>Status</span>
                <span>Price</span>
              </div>
              <ul className="studio-rows">
                {data.items.map((style) => (
                  <li key={style.id}>
                    <Link className="studio-style-row" to={`/backoffice/styles/${style.id}/edit`}>
                      <span className="studio-style-name">
                        <span className="studio-thumb">
                          <ProtectedPhoto
                            styleId={style.id}
                            photo={style.draft.photos[0]}
                            name={style.draft.name}
                          />
                        </span>
                        <span>
                          <strong>{style.draft.name || 'Untitled style'}</strong>
                          {style.featuredOrder !== null && (
                            <small>Featured · Position {style.featuredOrder}</small>
                          )}
                        </span>
                      </span>
                      <span className={'studio-status status-' + style.status}>
                        {statusNames[style.status]}
                      </span>
                      <span className="studio-price">{formatPrice(style.draft.price)}</span>
                    </Link>
                  </li>
                ))}
              </ul>
            </>
          )}
          {data.total > pageSize && (
            <nav className="studio-pagination" aria-label="Catalog pages">
              <button disabled={page === 1} onClick={() => setPage(page - 1)}>
                Previous
              </button>
              <span>
                Page {page} of {Math.ceil(data.total / pageSize)}
              </span>
              <button disabled={page * pageSize >= data.total} onClick={() => setPage(page + 1)}>
                Next
              </button>
            </nav>
          )}
        </section>
      )}
    </>
  );
}

/** Direct entry point for a new draft. A refresh does not create another style. */
export function NewStyle() {
  const { api } = useAuth();
  const navigate = useNavigate();
  const create = useMutation({
    mutationFn: async () => (await api.post<ManagedStyle>(stylesPath)).data,
    onSuccess: (record) => navigate('/backoffice/styles/' + record.id + '/edit', { replace: true }),
  });
  return (
    <>
      <Link className="page-action page-back" to="/backoffice/styles">Back to catalog</Link>
      <header className="studio-heading">
        <div>
          <h1>New style</h1>
          <p>Start a private draft, then add your garment details.</p>
        </div>
      </header>
      <button className="studio-primary" disabled={create.isPending} onClick={() => create.mutate()}>
        Create draft
      </button>
      {create.isError && <p role="alert">{problemText(create.error)}</p>}
    </>
  );
}
