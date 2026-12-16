import { brandTextColor, NigerianLocationFields, StyleForm } from 'tailorspadi-shared';
import { LogoColours } from './LogoColours';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link, Navigate } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ProblemAlert, TextField, applyServerErrors, phoneProblem, toProblem, useAuth,
  type CompleteResult, type OnboardingBusiness, type OnboardingState, type SubdomainPreview,
} from 'tailorspadi-shared';

const STEPS = ['Business', 'Branding', 'Web address', 'Review'] as const;
const BUSINESS_FIELDS = ['businessName', 'description', 'phone', 'whatsApp', 'email', 'address', 'city', 'state', 'country'] as const;
const COLOR = /^#[0-9A-Fa-f]{6}$/;

function Progress({ step }: { step: number }) {
  return (
    <ol className="list-inline mb-4" aria-label="Progress">
      {STEPS.map((label, index) => (
        <li key={label} className={`list-inline-item ${index + 1 === step ? 'fw-bold' : 'text-secondary'}`} aria-current={index + 1 === step ? 'step' : undefined}>
          {index + 1}. {label}
        </li>
      ))}
    </ol>
  );
}

export function OnboardingPage() {
  const { api, session } = useAuth();
  const queryClient = useQueryClient();
  const [step, setStep] = useState<number | null>(null);
  const [result, setResult] = useState<CompleteResult | null>(null);

  const state = useQuery({
    queryKey: ['onboarding', session?.user.id],
    queryFn: async () => (await api.get<OnboardingState>('/onboarding')).data,
    staleTime: 0,
    retry: false,
  });

  useEffect(() => {
    if (state.data && step === null) {
      setStep(state.data.step);
    }
  }, [state.data, step]);

  const refresh = (data: OnboardingState) => queryClient.setQueryData(['onboarding', session?.user.id], data);

  if (result) { return <Done result={result} />; }
  if (state.isError && toProblem(state.error).code === 'business_already_exists') {
    return <Navigate to="/businesses" replace />;
  }
  if (state.isError) {
    return <div role="alert"><p>We could not load your setup.</p><button className="btn btn-outline-secondary" onClick={() => void state.refetch()}>Try again</button></div>;
  }
  if (state.isPending || step === null) {
    return <p role="status">Loading...</p>;
  }

  const data = state.data;
  return (
    <StyleForm>
      <p className="eyebrow">Set up your business</p>
      <Progress step={step} />
      {step === 1 && <BusinessStep data={data} onSaved={(next) => { refresh(next); setStep(2); }} />}
      {step === 2 && <BrandingStep data={data} onSaved={(next) => { refresh(next); setStep(3); }} onBack={() => setStep(1)} />}
      {step === 3 && <AddressStep data={data} onSaved={(next) => { refresh(next); setStep(4); }} onBack={() => setStep(2)} />}
      {step === 4 && <ReviewStep data={data} onEdit={setStep} onDone={setResult} />}
    </StyleForm>
  );
}

function BusinessStep({ data, onSaved }: { data: OnboardingState; onSaved(state: OnboardingState): void }) {
  const { api } = useAuth();
  const [error, setError] = useState<string | null>(null);
  const { register, handleSubmit, watch, setValue, setError: setFieldError, formState: { errors, isSubmitting } } =
    useForm<OnboardingBusiness>({
      mode: 'onTouched',
      defaultValues: { ...data.business, country: data.business.country || 'Nigeria' },
    });

  const onSubmit = handleSubmit(async (values) => {
    setError(null);
    try {
      onSaved((await api.put<OnboardingState>('/onboarding/business', values)).data);
    } catch (caught) {
      setError(applyServerErrors(toProblem(caught), setFieldError, BUSINESS_FIELDS));
    }
  });

  return (
    <form onSubmit={onSubmit} noValidate>
      <h1 className="h3">Tell us about your business</h1>
      <ProblemAlert message={error} />
      <TextField<OnboardingBusiness> name="businessName" label="Business name" register={register} errors={errors}
        options={{ required: 'Enter your business name', minLength: { value: 2, message: 'At least 2 characters' }, maxLength: { value: 100, message: 'At most 100 characters' } }} />
      <TextField<OnboardingBusiness> name="description" label="Short description (optional)" register={register} errors={errors} options={{ maxLength: { value: 1000, message: 'At most 1000 characters' } }} />
      <div className="business-contact-fields">
        <TextField<OnboardingBusiness> name="phone" label="Phone" type="tel" register={register} errors={errors} options={{ validate: (value) => phoneProblem(value) ?? true }} />
        <TextField<OnboardingBusiness> name="whatsApp" label="WhatsApp (optional)" type="tel" register={register} errors={errors} options={{ validate: (value) => phoneProblem(value, false) ? 'Enter a valid WhatsApp number with 7–15 digits' : true }} />
      </div>
      <TextField<OnboardingBusiness> name="email" label="Business email" type="email" register={register} errors={errors}
        hint="Customers can contact your business at this address. It does not change your sign-in email."
        options={{ required: 'Enter a business email', pattern: { value: /^\S+@\S+\.\S+$/, message: 'Enter a valid email' } }} />
      <TextField<OnboardingBusiness> name="address" label="Address" register={register} errors={errors} />
      <NigerianLocationFields api={api} state={watch('state')} city={watch('city')} onChange={(state, city) => {
        setValue('state', state);
        setValue('city', city);
        setValue('country', 'Nigeria');
      }} />
      {(errors.state || errors.city) && <p role="alert">{errors.state?.message ?? errors.city?.message}</p>}
      <button className="btn btn-primary" disabled={isSubmitting}>{isSubmitting ? 'Saving...' : 'Continue'}</button>
    </form>
  );
}

interface BrandingForm { primaryColor: string; secondaryColor: string }

function BrandingStep({ data, onSaved, onBack }: { data: OnboardingState; onSaved(state: OnboardingState): void; onBack(): void }) {
  const { api } = useAuth();
  const [error, setError] = useState<string | null>(null);
  const [logo, setLogo] = useState<string | null>(data.branding.logoPreviewDataUrl);
  const [uploading, setUploading] = useState(false);
  const { register, handleSubmit, watch, setValue, formState: { errors, isSubmitting } } =
    useForm<BrandingForm>({ defaultValues: { primaryColor: data.branding.primaryColor, secondaryColor: data.branding.secondaryColor } });
  const colors = watch();
  const primary = COLOR.test(colors.primaryColor) ? colors.primaryColor : '#164A41';
  const accent = COLOR.test(colors.secondaryColor) ? colors.secondaryColor : '#C9A227';
  const shopName = data.business.businessName.trim() || 'Your shop';

  async function upload(file: File | undefined) {
    if (!file) {
      return;
    }
    setError(null);
    setUploading(true);
    try {
      const form = new FormData();
      form.append('file', file);
      const response = await api.post<OnboardingState>('/onboarding/logo', form, { headers: { 'Content-Type': undefined } });
      setLogo(response.data.branding.logoPreviewDataUrl);
    } catch (caught) {
      const problem = toProblem(caught);
      setError(problem.code === 'invalid_image' ? 'Use a PNG, JPEG or WebP image.' : problem.title);
    } finally {
      setUploading(false);
    }
  }

  const onSubmit = handleSubmit(async (values) => {
    setError(null);
    try {
      onSaved((await api.put<OnboardingState>('/onboarding/branding', values)).data);
    } catch (caught) {
      setError(toProblem(caught).title);
    }
  });

  return (
    <form className="branding-step" onSubmit={onSubmit} noValidate>
      <h1 className="h3">Make it yours</h1>
      <figure className="brand-preview">
        <figcaption>Storefront preview</figcaption>
        <div className="brand-preview-header" style={{ backgroundColor: primary, color: brandTextColor(primary), borderColor: accent }}>
          <span className="brand-preview-mark" aria-hidden="true">
            {logo ? <img src={logo} alt="" /> : Array.from(shopName)[0].toUpperCase()}
          </span>
          <strong>{shopName}</strong>
        </div>
      </figure>
      <ProblemAlert message={error} />
      <div className="mb-3">
        <div className="brand-upload">
          <div><strong>Shop logo <small>(optional)</small></strong><small id="logo-format">PNG, JPEG or WebP</small></div>
          <input id="logo" type="file" accept="image/png,image/jpeg,image/webp" className="visually-hidden" aria-describedby="logo-format" disabled={uploading || isSubmitting}
            onChange={(event) => { void upload(event.target.files?.[0]); event.target.value = ''; }} />
          <label htmlFor="logo">{uploading ? 'Uploading…' : logo ? 'Replace logo' : 'Choose logo'}</label>
        </div>
        {logo && <LogoColours key={logo} logo={logo}
          onPick={(name, colour) => setValue(name, colour, { shouldValidate: true, shouldDirty: true })} />}
      </div>
      <div className="brand-colours">
        {(['primaryColor', 'secondaryColor'] as const).map((name) => {
          const label = name === 'primaryColor' ? 'Primary colour' : 'Secondary colour';
          return (
            <div key={name}>
              <label htmlFor={`field-${name}`} className="form-label">{label}</label>
              <div className="d-flex gap-2">
                <input type="color" className="form-control form-control-color flex-shrink-0"
                  aria-label={`Pick ${label.toLowerCase()}`} title={`Pick ${label.toLowerCase()}`}
                  value={COLOR.test(colors[name]) ? colors[name] : '#000000'}
                  onChange={(event) => setValue(name, event.target.value.toUpperCase(), { shouldValidate: true, shouldDirty: true })} />
                <input id={`field-${name}`} className={`form-control${errors[name] ? ' is-invalid' : ''}`}
                  aria-invalid={errors[name] ? true : undefined}
                  aria-describedby={errors[name] ? `field-${name}-error` : undefined}
                  {...register(name, { required: 'Choose a colour', pattern: { value: COLOR, message: 'Use the form #RRGGBB' } })} />
              </div>
              {errors[name] && <div id={`field-${name}-error`} className="invalid-feedback d-block">{errors[name]?.message}</div>}
              <small className="brand-colour-hint">{name === 'primaryColor' ? 'Shop header and buttons' : 'Borders and accents'}</small>
            </div>
          );
        })}
      </div>
      <div className="brand-step-actions">
        <button type="button" className="btn btn-outline-secondary" disabled={isSubmitting || uploading} onClick={onBack}>Back</button>
        <button className="btn btn-primary" disabled={isSubmitting || uploading}>{isSubmitting ? 'Saving…' : 'Continue'}</button>
      </div>
    </form>
  );
}

function useAddressPreview(data: OnboardingState) {
  const { api } = useAuth();
  return useQuery({
    queryKey: ['onboarding-address', data.draftId, data.business.businessName],
    queryFn: async () => (await api.post<SubdomainPreview>('/onboarding/subdomain/preview', {})).data,
    staleTime: 0,
    retry: false,
  });
}

function CopyableAddress({ url }: { url: string }) {
  const [copyFeedback, setCopyFeedback] = useState<{ copied: boolean } | null>(null);
  useEffect(() => { setCopyFeedback(null); }, [url]);
  useEffect(() => {
    if (!copyFeedback?.copied) return;
    const timer = window.setTimeout(() => setCopyFeedback(null), 3000);
    return () => window.clearTimeout(timer);
  }, [copyFeedback]);

  async function copyAddress() {
    try {
      await navigator.clipboard.writeText(url);
      setCopyFeedback({ copied: true });
    } catch {
      setCopyFeedback({ copied: false });
    }
  }

  return <>
    <div className="shop-address-row">
      <strong className="shop-address-url" dir="ltr">{url}</strong>
      <button type="button" className="shop-address-copy" title="Copy storefront address" aria-label="Copy storefront address"
        onClick={() => void copyAddress()}>
        <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" aria-hidden="true">
          <rect x="8" y="8" width="12" height="13" rx="2" />
          <path d="M15 8V5a2 2 0 0 0-2-2H5a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h3" />
        </svg>
      </button>
    </div>
    {copyFeedback && <span role="status">{copyFeedback.copied ? 'Address copied.' : 'Select the address and copy it manually.'}</span>}
  </>;
}

function AddressStep({ data, onSaved, onBack }: { data: OnboardingState; onSaved(state: OnboardingState): void; onBack(): void }) {
  const { api } = useAuth();
  const [saving, setSaving] = useState(false);

  const [error, setError] = useState<string | null>(null);
  const address = useAddressPreview(data);
  const preview = address.data;
  const problem = address.isError ? toProblem(address.error) : null;
  const canContinue = preview?.available && !address.isFetching && !address.isError;

  async function saveAddress() {
    setSaving(true);
    setError(null);
    try {
      const response = await api.put<OnboardingState>('/onboarding/subdomain', {});
      onSaved(response.data);
    } catch (caught) {
      setError(toProblem(caught).title);
    } finally {
      setSaving(false);
    }
  }

  return (
    <section className="address-step">
      <h1 className="h3">Your web address</h1>
      <p>Your business name sets the address customers will use to visit your shop.</p>
      <div className="shop-address-panel" role="status">
        <span className="shop-address-label">Storefront address</span>
        {preview && <CopyableAddress url={preview.url} />}
        {address.isFetching && <span>Checking availability…</span>}
        {problem && <span>{problem.errors.slugBase?.[0] ?? problem.title}</span>}
        {!address.isFetching && !problem && preview && <span>{preview.available
          ? 'Available to use when you launch.' : 'This address is currently unavailable.'}</span>}
      </div>
      {(problem || preview?.available === false) && <div className="location-retry mt-2">
        <button type="button" disabled={address.isFetching} onClick={() => void address.refetch()}>Check again</button>
      </div>}
      <ProblemAlert message={error} />
      <div className="brand-step-actions">
        <button type="button" className="btn btn-outline-secondary" disabled={saving} onClick={onBack}>Back</button>
        <button className="btn btn-primary" disabled={!canContinue || saving} onClick={() => void saveAddress()}>{saving ? 'Saving…' : 'Continue to review'}</button>
      </div>
    </section>
  );
}

function ReviewStep({ data, onEdit, onDone }: { data: OnboardingState; onEdit(step: 1 | 2 | 3): void; onDone(result: CompleteResult): void }) {
  const { api } = useAuth();
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function launch() {
    if (!data.draftId) { return; }
    setBusy(true);
    setError(null);
    try {
      const response = await api.post<CompleteResult>('/onboarding/complete', { draftId: data.draftId });
      onDone(response.data);
    } catch (caught) {
      setError(toProblem(caught).title);
      setBusy(false);
    }
  }

  const { business, branding } = data;
  const address = useAddressPreview(data);
  const location = [business.address, business.city, business.state, business.country].filter(Boolean).join(', ');
  const primary = COLOR.test(branding.primaryColor) ? branding.primaryColor : '#164A41';
  return (
    <section className="launch-review">
      <h1 className="h3">Review and launch</h1>
      <ProblemAlert message={error} />
      <div className="brand-preview">
        <div className="brand-preview-header" style={{ backgroundColor: primary, color: brandTextColor(primary), borderColor: branding.secondaryColor }}>
          <span className="brand-preview-mark" aria-hidden="true">{branding.logoPreviewDataUrl
            ? <img src={branding.logoPreviewDataUrl} alt="" /> : Array.from(business.businessName)[0]}</span>
          <strong>{business.businessName}</strong>
        </div>
        <div className="review-brand-row">
          <div className="review-palette">{(['primaryColor', 'secondaryColor'] as const).map(name =>
            <span key={name}><i aria-hidden="true" style={{ backgroundColor: branding[name] }} />
              {name === 'primaryColor' ? 'Primary' : 'Accent'} <small>{branding[name]}</small></span>)}</div>
          <button type="button" className="review-edit" disabled={busy} onClick={() => onEdit(2)}>Edit branding</button>
        </div>
      </div>
      <div className="review-section-heading">
        <h2>Business details</h2>
        <button type="button" className="review-edit" disabled={busy} onClick={() => onEdit(1)}>Edit details</button>
      </div>
      <dl className="review-details">
        {business.description && <><dt>Description</dt><dd>{business.description}</dd></>}
        <dt>Phone</dt><dd>{business.phone}</dd>
        {business.whatsApp && <><dt>WhatsApp</dt><dd>{business.whatsApp}</dd></>}
        <dt>Email</dt><dd>{business.email}</dd>
        {location && <><dt>Location</dt><dd>{location}</dd></>}
        <dt>Web address</dt><dd>{address.data?.url ? <CopyableAddress url={address.data.url} /> : (address.isFetching ? 'Checking address…' :
          <button type="button" className="review-edit" disabled={busy} onClick={() => onEdit(3)}>Check address</button>)}</dd>
      </dl>
      <div className="brand-step-actions">
        <button type="button" className="btn btn-outline-secondary" disabled={busy} onClick={() => onEdit(3)}>Back</button>
        <button className="btn btn-primary" onClick={() => void launch()} disabled={busy}>{busy ? 'Launching…' : 'Launch my business'}</button>
      </div>
    </section>
  );
}

function Done({ result }: { result: CompleteResult }) {
  return (
    <div className="launch-complete">
      <StyleForm>
        <h1>{result.businessName} is live</h1>
        <div className="shop-address-panel">
          <span className="shop-address-label">Your storefront address</span>
          <CopyableAddress url={result.websiteUrl} />
        </div>
        <div className="launch-links">
          <a className="btn btn-primary" href={result.backofficeUrl}>Open backoffice</a>
          <a className="btn btn-outline-secondary" href={result.websiteUrl}>Visit storefront</a>
        </div>
        <p className="launch-signin-note">Sign in with your TailorSpadi account to manage your shop.</p>
        <Link className="launch-workspace-link" to="/businesses">← Back to my workspace</Link>
      </StyleForm>
    </div>
  );
}
