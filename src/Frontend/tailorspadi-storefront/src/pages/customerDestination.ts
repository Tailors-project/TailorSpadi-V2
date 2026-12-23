/** Permit only same-shop cart destinations and reconstruct the one expected query parameter. */
export function customerDestination(search: string) {
  const target = new URLSearchParams(search).get('returnTo') ?? '';
  const match = /^(\/cart(?:\/review)?)(?:\?item=([a-zA-Z0-9-]+))?$/.exec(target);
  return match ? match[1] + (match[2] ? '?item=' + match[2] : '') : '/customer';
}
