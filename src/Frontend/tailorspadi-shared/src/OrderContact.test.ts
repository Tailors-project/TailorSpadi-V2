import { expect, it } from 'vitest';
import { whatsAppDraft } from './OrderContact';

it('opens an editable draft for a Nigerian phone number', () => {
  expect(whatsAppDraft('0803 123 4567', 'Order #4 & #5'))
    .toBe('https://wa.me/2348031234567?text=Order%20%234%20%26%20%235');
  expect(whatsAppDraft('+44 7123 456789', 'Hello')).toBe('https://wa.me/447123456789?text=Hello');
  expect(whatsAppDraft('', 'Hello')).toBeNull();
});
