import { useTenant } from './tenant';
import { phoneProblem } from './phone';
import type { OrderDetails } from './Orders';

export function whatsAppDraft(phone: string, message: string) {
  if (phoneProblem(phone)) return null;
  const digits = phone.replace(/\D/g, '').replace(/^00/, '').replace(/^0(?=\d{10}$)/, '234');
  if (digits.startsWith('0')) return null;
  return 'https://wa.me/' + digits + '?text=' + encodeURIComponent(message);
}

export function OrderContact({ details, management }: { details: OrderDetails; management: boolean }) {
  const tenant = useTenant();
  const { order } = details;
  const phone = management ? details.phone : tenant.phone;
  const recipient = management ? phone : tenant.whatsApp || phone;
  const message = management
    ? 'Hello, this is ' + tenant.name + ' about order ' + order.number + '. ' +
      (details.walkIn ? '' : window.location.origin + '/customer/orders/' + order.id)
    : 'Hello, I have a question about my order ' + order.number + '.';
  const draft = whatsAppDraft(recipient, message);
  return <div className="order-heading">
    {management && <strong>{order.customerName}</strong>}
    {phone && <a className="page-action" href={'tel:' + phone}>Call {management ? phone : 'the tailor'}</a>}
    {draft && <a className="page-action" href={draft} target="_blank" rel="noopener noreferrer">Message on WhatsApp</a>}
    {management && details.email && <a href={'mailto:' + details.email}>{details.email}</a>}
  </div>;
}
