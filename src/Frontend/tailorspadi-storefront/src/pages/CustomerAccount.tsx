import { PersonalProfile, History, measurementDue } from 'tailorspadi-shared';
import { Link } from 'react-router-dom';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useQueryClient } from '@tanstack/react-query';
import { NigerianLocationFields, toProblem, useAuth } from 'tailorspadi-shared';
import { measurementPath, MeasurementEditor, type MeasurementProfile } from './Measurements';
import { useShopQuery } from './shopApi';
import { Retry } from './Catalog';

interface Personal {
  firstName: string;
  lastName: string;
  phone: string;
  email: string;
}
interface Address {
  id: string;
  label: string;
  line1: string;
  city: string;
  state: string;
  country: string;
}
function ProfileForm({ profile }: { profile: Personal }) {
  const { api } = useAuth();
  const client = useQueryClient();
  const { register, handleSubmit, formState } = useForm({ defaultValues: profile });
  const [message, setMessage] = useState('');
  return (
    <form
      className="sheet-form"
      onSubmit={handleSubmit(async ({ firstName, lastName, phone }) => {
        try {
          await api.put('/customer/profile', { firstName, lastName, phone });
          await client.invalidateQueries({ queryKey: ['shop'] });
          setMessage('Contact details saved.');
        } catch (e) {
          setMessage(toProblem(e).title);
        }
      })}
    >
      <label>
        First name
        <input required {...register('firstName')} />
      </label>
      <label>
        Last name
        <input required {...register('lastName')} />
      </label>
      <label>
        Phone number
        <input type="tel" {...register('phone')} />
      </label>
      <p>{profile.email}</p>
      <button className="solid-action" disabled={formState.isSubmitting}>Save contact details</button>
      <span role="status">{message}</span>
    </form>
  );
}
function AddressEditor({ address, close }: { address?: Address; close: () => void }) {
  const { api } = useAuth();
  const client = useQueryClient();
  const { register, handleSubmit, watch, setValue, formState } = useForm({
    defaultValues: address ?? { label: '', line1: '', city: '', state: '', country: 'Nigeria' },
  });
  const [error, setError] = useState('');
  const fields = [
    ['label', 'Address name'],
    ['line1', 'Street address'],
  ] as const;
  return (
    <form
      className="sheet-form"
      onSubmit={handleSubmit(async (values) => {
        try {
          if (address) await api.put('/customer/addresses/' + address.id, values);
          else await api.post('/customer/addresses', values);
          await client.invalidateQueries({ queryKey: ['shop'] });
          close();
        } catch (e) {
          setError(toProblem(e).title);
        }
      })}
    >
      {fields.map(([key, label]) => (
        <label key={key}>
          {label}
          <input required autoFocus={key === 'label'} {...register(key)} />
        </label>
      ))}
      <NigerianLocationFields api={api} state={watch('state')} city={watch('city')} required onChange={(state, city) => {
        setValue('state', state);
        setValue('city', city);
        setValue('country', 'Nigeria');
      }} />
      {error && <p role="alert">{error}</p>}
      <div className="action-row">
        <button className="solid-action" disabled={formState.isSubmitting}>Save address</button>
        <button type="button" onClick={close}>
          Cancel
        </button>
      </div>
    </form>
  );
}

export function CustomerAccount() {
  const { api, logout } = useAuth();
  const profile = useShopQuery<Personal>('/customer/profile');
  const addresses = useShopQuery<Address[]>('/customer/addresses');
  const measurements = useShopQuery<MeasurementProfile[]>(measurementPath);
  const [editor, setEditor] = useState<MeasurementProfile | 'new' | null>(null);
  const [address, setAddress] = useState<Address | 'new' | null>(null);
  const [error, setError] = useState('');
  const client = useQueryClient();
  async function remove(path: string, label: string) {
    if (!window.confirm('Remove ' + label + '?')) return;
    try {
      await api.delete(path);
      setEditor((current) =>
        current && current !== 'new' && path === measurementPath + '/' + current.id ? null : current,
      );
      setAddress((current) =>
        current && current !== 'new' && path === '/customer/addresses/' + current.id ? null : current,
      );
      await client.invalidateQueries({ queryKey: ['shop'] });
      await client.invalidateQueries({ queryKey: ['cart'] });
    } catch (e) {
      setError(toProblem(e).title);
    }
  }
  return (
    <section className="account-page">
      <div className="section-title">
        <h1>My account</h1>
        <Link className="page-action" to="/customer/orders/designs">Custom designs</Link>
        <Link className="page-action" to="/customer/orders">My orders</Link>
        <button onClick={() => void logout()}>Sign out</button>
      </div>
      {error && <p role="alert">{error}</p>}
      <section>
        <h2>Measurement profiles</h2>
        <p>
          Use your saved measurements across shops. Each tailor receives only the fields needed for garments
          you order.
        </p>
        {measurements.isPending && <p role="status">Loading measurement profiles…</p>}
        {measurements.isError && <Retry retry={() => void measurements.refetch()} />}
        {measurements.data?.length === 0 && !editor && <p>No saved measurement profiles yet.</p>}
        {measurements.data?.map((p) => (
          <div className="account-row" key={p.id}>
            <strong>{[p.wearer, p.name].filter(Boolean).join(' · ')}</strong>
            <span>
              {Object.keys(p.values).length} measurements · {p.unit}
            </span>
            <button aria-label={'Edit ' + (p.name || p.wearer)} onClick={() => setEditor(p)}>Edit</button>
            {measurementDue(p.confirmedAtUtc) && <p>Review and save to confirm your measurements.</p>}
            <History versions={p.history} unit={p.unit} />
            <button aria-label={'Remove ' + (p.name || p.wearer)} onClick={() => void remove(measurementPath + '/' + p.id, p.name || p.wearer || 'profile')}>Remove</button>
          </div>
        ))}
        {editor ? (
          <MeasurementEditor
            key={editor === 'new' ? 'new' : editor.id}
            profile={editor === 'new' ? undefined : editor}
            onCancel={() => setEditor(null)}
            onSave={() => setEditor(current => current === editor ? null : current)}
          />
        ) : (
          <button onClick={() => setEditor('new')}>Create profile</button>
        )}
      </section>
      <section>
        <h2>Addresses</h2>
        {addresses.isPending && <p role="status">Loading addresses…</p>}
        {addresses.isError && <Retry retry={() => void addresses.refetch()} />}
        {addresses.data?.length === 0 && !address && <p>No saved addresses yet.</p>}
        {addresses.data?.map((a) => (
          <div className="account-row" key={a.id}>
            <strong>{a.label}</strong>
            <span>{[a.line1, a.city, a.state, a.country].filter(Boolean).join(', ')}</span>
            <button aria-label={'Edit ' + a.label} onClick={() => setAddress(a)}>Edit</button>
            <button aria-label={'Remove ' + a.label} onClick={() => void remove('/customer/addresses/' + a.id, a.label)}>Remove</button>
          </div>
        ))}
        {address ? (
          <AddressEditor key={address === 'new' ? 'new' : address.id} address={address === 'new' ? undefined : address} close={() => setAddress(null)} />
        ) : (
          <button onClick={() => setAddress('new')}>Add address</button>
        )}
      </section>
      <section>
        <h2>Contact details</h2>
        {profile.isPending && <p role="status">Loading contact details…</p>}
        {profile.isError && <Retry retry={() => void profile.refetch()} />}
        {profile.data && <PersonalProfile customer />}
        {profile.data && <ProfileForm profile={profile.data} />}
      </section>
    </section>
  );
}
