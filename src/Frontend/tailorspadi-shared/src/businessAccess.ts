import { createContext, useContext } from 'react';

// Only the business owner receives null. Other callers start with no business permissions.
export const BusinessAccess = createContext<readonly string[] | null>([]);

export function useAccessKey() {
  return useContext(BusinessAccess)?.join(',') ?? 'owner';
}

export function useBusinessAccess() {
  const rights = useContext(BusinessAccess);
  return (...actions: string[]) => rights === null || actions.some(action => rights.includes(action));
}
