import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { toProblem, useAuth, type CatalogCategory } from 'tailorspadi-shared';

const endpoint = '/admin/catalog/categories';

export function PlatformCategories() {
  const { api } = useAuth();
  const opener = useRef<HTMLButtonElement>(null);
  const [editing, setEditing] = useState<CatalogCategory | 'new' | null>(null);
  const list = useQuery({
    queryKey: ['admin', 'catalog-categories'],
    queryFn: async () => (await api.get<CatalogCategory[]>(endpoint)).data,
  });
  const mutation = useMutation({
    mutationFn: async (action: { id?: string; data?: Pick<CatalogCategory, 'name' | 'sortOrder' | 'active'> }) => {
      if (!action.data) await api.delete(endpoint + '/' + action.id);
      else if (action.id) await api.put(endpoint + '/' + action.id, action.data);
      else await api.post(endpoint, action.data);
    },
    onSuccess: async () => {
      setEditing(null);
      await list.refetch();
    },
  });
  useEffect(() => {
    if (!editing && !mutation.isPending) opener.current?.focus();
  }, [editing, mutation.isPending]);
  const current = editing && editing !== 'new' ? editing : undefined;
  function select(category: typeof editing) {
    mutation.reset();
    setEditing(category);
  }
  function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const fields = new FormData(event.currentTarget);
    mutation.mutate({ id: current?.id, data: {
      name: String(fields.get('name')).trim(), active: fields.has('active'), sortOrder: Number(fields.get('position')),
    } });
  }

  return <section className="placeholder-card p-4">
    <Link className="page-action page-back" to="/admin">Administration</Link>
    <h1 className="mt-3">Style categories</h1>
    <p>Active categories are available to every tailor. Deactivate a category to keep existing styles assigned while hiding it from new selections.</p>
    <button className="btn btn-success" disabled={!!editing || mutation.isPending} onClick={event => { opener.current = event.currentTarget; select('new'); }}>Add category</button>
    {editing && <form key={current?.id ?? 'new'} className="category-editor my-3" onSubmit={save}>
      <fieldset disabled={mutation.isPending}>
        <legend>{current ? 'Edit category' : 'New category'}</legend>
        <label className="form-label d-block">Category name<input className="form-control" name="name" autoFocus maxLength={80} required defaultValue={current?.name} /></label>
        <label className="form-label d-block">Display order<input className="form-control" type="number" name="position" min={0} max={2147483647} step={1} required defaultValue={current?.sortOrder ?? 0} /></label>
        <label className="category-active"><input name="active" type="checkbox" defaultChecked={current?.active ?? true} /> Active</label>
        <button className="btn btn-success">{mutation.isPending ? 'Saving...' : 'Save category'}</button>{' '}
        <button type="button" className="btn btn-outline-secondary" onClick={() => select(null)}>Cancel</button>
      </fieldset>
    </form>}
    {mutation.isSuccess && <p className="alert alert-success mt-3" role="status">{mutation.variables.data ? 'Category saved.' : 'Category deleted.'}</p>}
    {mutation.isError && <p className="alert alert-danger mt-3" role="alert">{toProblem(mutation.error).title}</p>}
    {list.isPending && <p role="status">Loading categories…</p>}
    {list.isError && <p className="alert alert-danger mt-3" role="alert">Could not load categories. <button className="btn btn-outline-danger" disabled={list.isFetching} onClick={() => void list.refetch()}>{list.isFetching ? 'Retrying...' : 'Retry'}</button></p>}
    {list.isSuccess && list.data.length === 0 && <p className="admin-empty" role="status">No platform categories yet. Choose Add category to create the first one.</p>}
    <ul className="list-group list-group-flush mt-3">{list.data?.map(category =>
      <li className="list-group-item d-flex gap-2 align-items-center flex-wrap" key={category.id}>
        <div className="me-auto"><strong>{category.name}</strong><div>{category.active ? 'Active' : 'Inactive'} · Position {category.sortOrder}</div></div>
        <button className="btn btn-outline-secondary" disabled={!!editing || mutation.isPending} aria-label={'Edit ' + category.name} onClick={event => { opener.current = event.currentTarget; select(category); }}>Edit</button>
        <button aria-label={'Delete ' + category.name} className="btn btn-outline-danger" disabled={!!editing || mutation.isPending} onClick={() => {
          if (window.confirm('Delete ' + category.name + ' from the platform categories?')) {
            opener.current = null;
            mutation.mutate({ id: category.id });
          }
        }}>Delete</button>
      </li>)}</ul>
  </section>;
}
