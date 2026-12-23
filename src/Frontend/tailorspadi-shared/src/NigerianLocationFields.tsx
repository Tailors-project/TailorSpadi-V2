import { useQuery } from '@tanstack/react-query';
import { useId } from 'react';
import type { AxiosInstance } from 'axios';

interface StateLocations {
  state: string;
  cities: string[];
}

interface Props {
  api: AxiosInstance;
  state: string;
  city: string;
  required?: boolean;
  onChange: (state: string, city: string) => void;
}

export function NigerianLocationFields({ api, state, city, required, onChange }: Props) {
  const id = useId();
  const locations = useQuery({
    queryKey: ['locations', 'nigeria'],
    queryFn: async () => (await api.get<StateLocations[]>('/locations/nigeria')).data,
    staleTime: Infinity,
  });
  const states = locations.data ?? [];
  const cities = states.find((item) => item.state === state)?.cities ?? [];

  return (
    <>
      <div className="nigerian-location-fields">
        <div>
          <label className="form-label" htmlFor={id + '-state'}>State</label>
          <select id={id + '-state'} className="form-select" value={state} required={required}
            onChange={(event) => onChange(event.target.value, '')}>
            <option value="">Select a state</option>
            {state && !states.some((item) => item.state === state) && <option>{state}</option>}
            {states.map((item) => <option key={item.state}>{item.state}</option>)}
          </select>
        </div>
        <div>
          <label className="form-label" htmlFor={id + '-city'}>City</label>
          <select id={id + '-city'} className="form-select" value={city} required={required} disabled={!state}
            onChange={(event) => onChange(state, event.target.value)}>
            <option value="">{state ? 'Select a city' : 'Select a state first'}</option>
            {city && !cities.includes(city) && <option>{city}</option>}
            {cities.map((name) => <option key={name}>{name}</option>)}
          </select>
        </div>
      </div>
      {locations.isPending && !locations.isFetched && <p role="status">Loading states and cities…</p>}
      {locations.isFetched && !locations.isSuccess && (
        <div className="location-retry">
          <span role="status">{locations.isFetching ? 'Loading states and cities…' : 'Could not load states and cities.'}</span>
          <button type="button" disabled={locations.isFetching} onClick={() => void locations.refetch()}>
            <span aria-hidden="true">↻</span> {locations.isFetching ? 'Retrying…' : 'Try again'}
          </button>
        </div>
      )}
    </>
  );
}
