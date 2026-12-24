import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useForm } from 'react-hook-form';
import { useAuth, type CatalogCategory } from 'tailorspadi-shared';
import { catalogPath, problemText, useCategories } from './catalog';

type CategoryForm = Pick<CatalogCategory, 'name' | 'active' | 'sortOrder'>;

function CategoryEditor({ category, onDone }: { category?: CatalogCategory; onDone: () => void }) {
  const { api } = useAuth();
  const client = useQueryClient();
  const { register, handleSubmit } = useForm<CategoryForm>({
    defaultValues: category ?? { name: '', active: true, sortOrder: 1 },
  });
  const [confirmDelete, setConfirmDelete] = useState(false);
  const mutation = useMutation({
    mutationFn: async (fields: CategoryForm | null) => {
      const base = catalogPath + '/categories';
      if (!fields && category) await api.delete(base + '/' + category.id);
      else if (category) await api.put(base + '/' + category.id, fields);
      else await api.post(base, fields);
    },
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['backoffice', 'categories'] });
      onDone();
    },
  });
  return (
    <form className="studio-panel" onSubmit={handleSubmit((fields) => mutation.mutate(fields))}>
      <h2>{category ? 'Edit category' : 'New category'}</h2>
      <fieldset disabled={mutation.isPending}>
        <div className="studio-fields">
          <label>
            Category name
            <input required maxLength={80} {...register('name', { required: true })} />
          </label>
          <label>
            Display order
            <input type="number" min="0" required {...register('sortOrder', { valueAsNumber: true })} />
          </label>
        </div>
        <label className="studio-check">
          <input type="checkbox" {...register('active')} /> Active category
        </label>
        <div className="studio-actions">
          <button className="studio-primary" type="submit">
            Save category
          </button>
          <button type="button" onClick={onDone}>
            Cancel
          </button>
          {category && !confirmDelete && (
            <button type="button" onClick={() => setConfirmDelete(true)}>
              Delete category
            </button>
          )}
        </div>
        {confirmDelete && (
          <div className="studio-confirm">
            <p>Delete {category?.name}?</p>
            <button type="button" onClick={() => mutation.mutate(null)}>
              Confirm delete
            </button>{' '}
            <button type="button" onClick={() => setConfirmDelete(false)}>
              Keep category
            </button>
          </div>
        )}
        {mutation.isError && <p role="alert">{problemText(mutation.error)}</p>}
      </fieldset>
    </form>
  );
}

export function Categories() {
  const categories = useCategories();
  const [selected, setSelected] = useState<CatalogCategory | 'new' | null>(null);
  return (
    <>
      <Link className="page-action page-back" to="/backoffice/styles">Back to styles</Link>
      <header className="studio-heading">
        <div>
          <h1>Categories</h1>
          <p>Organize your collection for shoppers.</p>
        </div>
        <button className="studio-primary" onClick={() => setSelected('new')}>
          New category
        </button>
      </header>
      {selected && (
        <CategoryEditor
          key={selected === 'new' ? 'new' : selected.id}
          category={selected === 'new' ? undefined : selected}
          onDone={() => setSelected(null)}
        />
      )}
      {categories.isLoading && <p role="status">Loading categories…</p>}
      {categories.isError && (
        <p role="alert">
          {problemText(categories.error)} <button onClick={() => void categories.refetch()}>Retry</button>
        </p>
      )}
      {categories.data &&
        (categories.data.length === 0 ? (
          <p className="studio-empty">No categories yet.</p>
        ) : (
          <ul className="studio-simple-list">
            {categories.data.map((item) => (
              <li key={item.id}>
                <div>
                  <strong>{item.name}</strong>
                  <small>
                    {item.active ? 'Active' : 'Inactive'} · Position {item.sortOrder}
                  </small>
                </div>
                {item.platform ? <small>Platform category</small> : <button onClick={() => setSelected(item)} aria-label={'Edit ' + item.name}>
                  Edit
                </button>}
              </li>
            ))}
          </ul>
        ))}
    </>
  );
}
