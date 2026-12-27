# Phase 3 requirements and implementation plan

Decisions 1–108 are agreed product requirements. Module 6A covers submission and acceptance. Module 6B covers wearers, measurements and fabric preparation. Module 6C covers custom work and order changes. Module 6D covers workshop stages, reminders and alterations. Module 6E covers confirmations, production sheets and labels. Module 7A covers optional manual payments. Modules 7B–7D cover fulfillment, notifications and reports. The [master plan](TailorSpadi_Master_Plan.md) defines module boundaries. The delivery sequence is a proposal.

## Module 6A verification

The [setup and order walkthrough](../README.md#try-the-catalog-and-cart) covers shop-specific online and walk-in orders. Detailed delivery workflows belong to Module 7B. Submission, review and subsequent changes appear in order history.

- Run `dotnet test tests/TailorSpadi.IntegrationTests --filter FullyQualifiedName~CartJourneyTests` against disposable PostgreSQL. The tests cover duplicate submission, stale prices, changes to reviewed measurement fields or values, unavailable cart lines, stable garment numbers, customer privacy, shop isolation and competing reviews.
- Run `npm test` to check the forms, including recovery from a cart conflict without losing the requested date.
- Run `npm run test:e2e -- tests/browser/orders.spec.ts` on the local HTTPS stack after migration. Two browser sessions submit a two-garment order, apply one completion date to both garments, verify customer visibility, create a walk-in order and decline another online order. This test uses temporary accounts and removes them on completion.

## Module 6B verification

- Open **Measurements** in the shop workspace. Review the preferred unit and starter templates, save a change and reload. Deleted templates stay deleted. Existing styles keep their unconfirmed fabric terms until the shop publishes a choice. New drafts default to customer supply.
- Save multiple wearers on a walk-in or customer account. Use **Customize one** to assign different profiles to identical garments. Check the original unit after switching display units, and check history after changing a value. Profiles with no known date or at least one year since confirmation offer a review.
- In an accepted order, open **Edit measurements and fabric**. Complete one garment, receive customer fabric, and check that other garments and saved profiles are untouched. The customer can see the receipt time. Only managers can see the receipt actor, photos, notes and leftovers through the management API.
- Run the 6A checks above. The browser journey also saves a fraction, verifies a fabric photo through the gateway and reloads saved shop templates. Workshop transitions and combined receipt with production start belong to 6D.

## Module 6C verification

- Open **Custom designs** in a customer account. Request a design with a description, reference photos and selected saved or new measurements. Check the quote under **Orders → Custom designs and quotes** as a manager. A revision, extension or resend publishes a new version. Only the latest unanswered quote is actionable. Acceptance creates one accepted order.
- Open **Order actions**. Pending customers can cancel immediately. On accepted orders request cancellation for one garment, withdraw, then submit again and approve as manager. Check that unrelated garments stay editable. Review the original dates and reasons in history.
- Test fixed and percentage discounts against the garment subtotal. Online charges and instruction changes require customer approval. For walk-ins record external agreement. Use **Repeat order** to prepare a new draft with fresh measurements, dates and pricing. Online catalog copies go to the cart, custom designs need fresh quotes, and manager copies use the walk-in form.
- Run `dotnet test tests/TailorSpadi.IntegrationTests --filter FullyQualifiedName~CustomWorkTests` and `npm run test:e2e -- tests/browser/custom-work.spec.ts`. Payment settlement warnings are covered by 7A. Delivery restrictions and notifications follow in 7B and 7C.

## Module 6D checks

- Use **Workshop** to review active and archived garments. Mark an order urgent and confirm the workspace count. The shop uses Lagos calendar dates. Upcoming covers days two through seven. Ready garments leave production reminders and stay active until handover.
- Select several garments, skip to ready and confirm the result for each. Test a hold, missing measurements, an undecided provider and combined receipt. Move work back with a reason and verify measurement corrections retain prior values in the shop history.
- Confirm handover of ready garments. Check that an alteration appears as separate active work. Decline a paid proposal and verify the original total and fulfillment remain intact.
- Run `dotnet test tests/TailorSpadi.IntegrationTests --filter FullyQualifiedName~WorkshopTests` and `npm run test:e2e -- tests/browser/custom-work.spec.ts --timeout=360000`.

## Module 6E checks

- Accept a multi-garment order and open its confirmation on both accounts. Compare prices, charges, discounts and due dates. Print A4 and download the PDF. Verify the WhatsApp draft contains a customer link only for online orders. Check paid and outstanding amounts with tracking on and off.
- Select individual garments and batch labels. Check wearer names and garment numbers. Confirm that workshop sheets omit pricing, contact fields and private notes, and labels omit measurements.
- Correct a measurement. Reprint the original sheet marked **Superseded** and search for its garment number in Workshop to find the current details. A customer and an owner in another shop must be denied.
- Run `dotnet test tests/TailorSpadi.IntegrationTests --filter FullyQualifiedName~WorkshopTests` and `npm run test:e2e -- tests/browser/orders.spec.ts --timeout=360000`.

## Module 7A checks

- Record an amount only, correct it with a reason and check customer history. Confirm that notes and correction reasons remain private. Repeat the original request and race two final payments. Only one payment should settle the balance.
- Set a default deposit, override it and cancel part of a discounted order. Check the revised deposit cap and any excess. Compare receipts today and this month with the dashboard in Lagos time.
- Verify that an outstanding balance requires acknowledgement for partial handover. Record a separate payment for an approved alteration. Disable and restore tracking, checking both order views, document versions, the dashboard and preserved entries.
- Run `dotnet test tests/TailorSpadi.IntegrationTests --filter FullyQualifiedName~PaymentTests` and `npm run test:e2e -- tests/browser/custom-work.spec.ts --timeout=360000`.

## Modules 7B–7D verification

- Use the [pickup and delivery walkthrough](../README.md#arrange-pickup-and-delivery) to check a split dispatch and confirm one garment. Verify that an unused delivery fee is cleared if the remaining garment is cancelled.
- Open a customer inbox alongside the order. Review the fee, mark updates read and switch off order emails. Ensure a second customer cannot access the first customer's messages.
- Compare delivery charges and closing balances on the page and in both downloads. Switch payment tracking off in another tab and export again. The download must omit payment rows.
- Run the fulfillment, notification, payment and report tests plus the browser journeys in `orders.spec.ts` and `custom-work.spec.ts`.

## Payment records

1. Customers place orders without paying through TailorsPadi. Tailors collect money independently. Platform subscriptions are separate.
2. Tailors can manually record deposits and instalments against an order. Calculate the remaining balance automatically.
3. Each business can switch tracking off. Hide payment fields, history and summaries while disabled and preserve all records.
4. Payment status never gates production.
5. When tracking is on and a balance remains, show the amount and require confirmation before release, including partial release. Keep the balance after fulfillment.
6. Give customers read-only access to their own payment history and balance. Keep internal notes private.
7. Correct mistakes through one **Correct payment** action with a reason. Preserve the original, reversing entry and replacement together.
8. Only amount is required. Offer **Pay full balance** and optional method and notes under **More details**. Capture order, customer, actor and timestamp automatically.
9. Reject amounts above the remaining balance and offer the correct amount. No customer credits.
10. Derive Unpaid, Partially paid or Fully paid automatically after every change.
11. No refund tracking. Settle returns of money outside the system. Never use corrections to disguise refunds.
12. No automatic payment notifications.
13. Show receipts today and this month, outstanding balances and the number of customers owing. Link to the affected customers and orders.
14. Enable tracking by default for new businesses.

## Orders, quotations and production

15. Online orders await tailor approval. The tailor can accept or decline before production.
16. Automatically accept tailor-created orders, including walk-ins, phone and WhatsApp orders.
17. Allow private custom garments with description, agreed price, quantity, measurements, instructions and optional photos without catalog registration.
18. Customers can submit custom designs with references, description, optional measurements and preferred date. Tailors quote price and completion date.
19. Customers accept or decline quotations. No in-app counteroffers. Tailors can revise quotations after external discussions.
20. Quotes expire after seven days by default. Tailors can extend or resend them.
21. Acceptance of a valid quote creates an accepted order once, carrying over the agreed details and photos without further approval.
22. Allow saved, new or deferred measurements at submission. Flag incomplete garments **Measurements pending**.
23. Prevent production for each garment missing required measurements. Other garments can proceed.
24. Tailors can complete or correct order measurements without changing saved profiles.
25. Lock measurements on production start. Explicit corrections require a reason and preserve previous values.
26. Track status, wearer, measurements, instructions and due date per physical garment. Derive overall order progress and support bulk updates.
27. Allow partial pickup and delivery. Show Partially fulfilled and retain order-level payments and release warnings.
28. Allow skipping intermediate stages. Support Awaiting production, Cutting, Sewing, Fitting, Finishing, Quality check, Ready for collection and Collected or delivered. Enforce prerequisites on skips.
29. Allow moving back before fulfillment with a reason and history.
30. Link free or paid post-collection alterations to the original garment. Capture work, expected date and charge without rewriting original fulfillment.
31. Customers can request alterations online with a description and optional photos. Tailors review requests.
32. Paid alterations support customer approval before work. Free work may proceed when accepted.
33. Default the approval checkbox on for each paid alteration. If skipped, record the tailor's confirmation of external agreement.

## Cancellations and scheduling

34. Customers can immediately cancel pending online orders before acceptance. Preserve history.
35. Accepted work requires a customer cancellation request with a reason and a tailor decision.
36. Allow cancellation by garment. Recalculate totals on approval and flag excess receipts for external settlement.
37. Tailors can cancel unfulfilled garments or whole eligible orders with confirmation and a customer-visible reason. Never cancel collected or delivered garments.
38. Pause production updates only on garments awaiting a cancellation decision. Restore the previous stage on decline.
39. Let customers withdraw pending requests and resume the prior stage.
40. Customers may request a preferred date without committing the tailor.
41. Suggest dates from acceptance plus catalog production time in calendar days. Allow changes and manual dates for custom work.
42. Require confirmed dates per garment on acceptance, including walk-ins. Offer one date for all.
43. Allow rescheduling without customer approval. Require a reason and preserve the earlier date. Show the change to the customer.
44. Group reminders by overdue, today, tomorrow and upcoming seven days. Include measurement blockers and exclude completed or cancelled production.
45. Notify customers automatically of revised dates and reasons.
46. Notify customers of individual garments ready for pickup or delivery. Combine garments marked ready together.

## Communication

47. Notify customers of acceptance, decline, missing measurements, fittings, schedule changes, readiness, cancellation decisions and fulfillment. Keep routine stages in the timeline. Exclude payments.
48. Provide both parties a real-time notification centre with unread count, history, links, mark read and mark all read.
49. Email important updates to the relevant parties, including new orders, quotations, responses and cancellation requests. Let users disable optional emails.
50. Open WhatsApp with editable prefilled messages for manual sending, including walk-ins. No automated WhatsApp.
51. No automated SMS. Offer a direct call action.
52. No browser push notifications.

## Pickup and delivery

53. Configure pickup only by default, delivery only or both per shop. Offer only supported methods.
54. Tailors set a delivery fee after reviewing the address. Show pending fees clearly, support zero and include charges in totals.
55. Request approval by default for paid delivery. Allow an externally agreed override or a switch to pickup where supported. Free delivery needs no approval.
56. Pending fee approval permits production and readiness but prevents dispatch.
57. Apply the original fee to the first dispatch. Allow separately approved optional charges for subsequent dispatches.
58. Tailors arrange delivery independently. Notify on dispatch with optional courier, phone, tracking reference or link and expected date. No logistics integration.
59. Either customer or tailor can confirm delivery once. Record actor and time.
60. Retain failed attempts and reasons. Allow rescheduling, address changes or supported pickup. Apply normal approval rules to extra fees.
61. Tailors confirm collection without OTP or signature. Record garments, time, actor and outstanding balance where applicable. Notify the customer.
62. For third-party pickup require collector name, allow phone and leave authorisation checks to the tailor.

## Documents, wearers and measurements

63. Generate branded order confirmations on acceptance for print, PDF and manual WhatsApp sharing. Include shop contacts, customer name and phone, order number and date, garments, quantities, prices, fees, dates and totals. Include paid and outstanding amounts only when enabled. Distinguish confirmation from proof of payment.
64. Printable production sheets per garment include wearer, identification, style, fabric, photos, measurements with units, instructions and due date. Exclude financial and contact details.
65. Assign a unique human-readable garment number per physical item, including identical units in one order.
66. Identify garments by their printed number. Authorised shop users can search for this number in Workshop, including archived work.
67. Offer single, batch and replacement labels printable on ordinary A4 paper. Include business, garment number, style and date. Exclude measurements, contacts and finances.
68. Print the wearer's full name on labels and production sheets.
69. Default wearer to customer. Allow different wearers per garment without separate accounts. The ordering customer retains payment and communication responsibility.
70. Customers can save reusable wearer profiles with full name and optional label. Profile edits leave submitted orders unchanged.
71. Support multiple private wearer profiles per shop walk-in record.
72. Preserve previous measurements automatically. Show latest by default with optional history.
73. After **one year** since update or confirmation offer confirm, update or provide later. Confirmation refreshes the timestamp.
74. Convert inches and centimetres for display without overwriting original values or accumulating rounding errors.
75. Default shop units to inches. Apply the preference to forms, sheets and history while allowing customer unit choice.
76. Support reusable templates and per-garment field adjustments for catalog and custom work.
77. No platform administrator management of measurement templates.
78. Seed editable private starter templates for each new shop. Allow create, customise, rename and delete.
79. Remember custom fields per shop, avoiding case-insensitive duplicates.
80. Provide optional editable instructions and unit-aware sample placeholders. Examples never populate saved values.
81. Warn on unusual measurements and allow confirmation, editing or unit correction. Reject invalid, zero or negative values.
82. Accept fractions and decimals, including eighths. Provide mobile shortcuts for quarter, half and three-quarter increments.

## Fabric, pricing and reporting

83. Track the provider per garment as customer, tailor or undecided.
84. Record customer fabric receipt with date, time and actor.
85. Block production until customer fabric is received. Offer combined receipt and start when measurements are complete.
86. Allow optional type, colour, quantity, unit, notes and photos under **Add fabric details**.
87. Optionally record remaining quantity and disposition as none, returned, stored or awaiting collection. Never block completion or collection.
88. Retain leftover records for reference only. No automatic reuse, reminders, deductions or inventory system.
89. Allow a combined price or optional sewing and fabric breakdown.
90. Default new catalog styles to sewing only. Confirm existing styles under Decision 102. Clearly identify when fabric is included.
91. Enforce advertised arrangements online. Direct exceptions to custom requests or direct discussion.
92. Allow optional fixed or percentage discounts capped at the garment subtotal. Exclude delivery.
93. Allow optional deposit requests when tracking is enabled. Show requested, received and remaining amounts without gating production.
94. Optional default deposit percentage starts disabled. Allow override or no deposit per order.
95. Allow itemised extra charges with description and amount. Apply approval rules to charges added after agreement.
96. Permit controlled changes after acceptance, retaining actor, change history and approval safeguards. Use alterations for collected garments.
97. Duplicate orders into editable drafts for customers or tailors. Recheck prices, availability, wearers, measurements and fabric. Never copy payments, discounts, production progress or dates.
98. Only tailors can flag urgent orders. Highlight them in the dashboard. Express charges are optional.
99. Automatically archive fulfilled, declined and cancelled orders. Search active and archived work by customer, phone, wearer and order or garment number. Filter by stage, date, urgency and balance. Keep active alterations in the workload and archived debts in summaries.
100. Provide today, week, month, year and custom date summaries with PDF and Excel exports. Include order value, discounts, delivery charges and order count. Show payments received, outstanding balances and distinct customers owing only with tracking enabled. Exclude expenses, profit and loss, payroll, tax, bank reconciliation, accounting ledgers and inventory valuation.

## Confirmed clarifications

101. Accept orders with an undecided fabric provider. Require confirmation before starting production, including stage skips. Offer inline confirmation and still require receipt of customer-supplied fabric.
102. Upgrade existing shops automatically without repeating onboarding. Enable payment tracking, disable default deposits, select pickup only, default to inches and seed editable starter templates. Preserve existing measurement values and units, customer records, prices and carts. Ask owners to confirm existing fabric arrangements and show a one-time settings review prompt.
103. After partial cancellation, reduce discounts proportionally to retained garment value, excluding delivery. Cap the revised deposit request at the revised total. Preserve recorded payments and warn about excess receipts for external settlement.
104. Track each paid alteration with separate payments and balance linked to the original garment. Reuse the simple payment form. Leave the original receipt and completed order balance unchanged.
105. Report order value by acceptance date, money received by actual receipt date and balances as of the end of the selected period. Use the business's local timezone. External refunds are outside these figures.
106. Allow cancellation requests in transit. Require confirmed return to the tailor before approval, even after failed delivery. Never cancel delivered garments. Review existing fees before charging for a new delivery attempt.
107. If a delivery-only customer declines a fee, allow a revised offer, free delivery or normal cancellation. Production can continue. Block dispatch until the arrangement is resolved.
108. Automatically version affected documents when details change. Show the latest version by default. Preserve prior versions for authorised users, mark them **Superseded** on viewing or reprinting and record who changed what and when. Print the version, print date and stable garment number on production sheets. Use the number on an older copy to find current details in Workshop.

## Proposed delivery sequence

Each row is a proposed implementation slice. Routes are relative to `/api`. Names illustrate boundaries and do not describe existing endpoints. Deliver each slice with tests before building on it.

| Priority | Data and API work | User flow and acceptance test |
| --- | --- | --- |
| 6A. Submit and accept | Add shop orders, garment snapshots, order numbers, revisions and history. POST customer orders from a cart revision and backoffice orders for walk-ins. Add accept and decline commands. | Review → submit → pending → accept with dates. Submit twice and get one order. Preserve unavailable cart lines. Reject stale prices. Split quantity two into two garment IDs. Allow missing measurements. |
| 6B. Wearers and materials | Extend profiles with wearer names, versions and confirmation dates. Add shop settings, templates, garment requirements, fabric terms and receipt events. | Select a family profile or walk-in, convert units, confirm old measurements and receive fabric. Verify editing a profile leaves orders intact. Check one-year threshold, fractions, placeholders and shop isolation. |
| 6C. Custom work and changes | Add requests, versioned quotes, private attachments, charge lines, discounts and decisions. POST quote acceptance, revision, order changes and cancellation actions. | Accept an unexpired offer once. Reject expired or superseded offers. Race cancellation against acceptance. Withdraw a single garment request and resume only that garment. Revalidate repeat orders. |
| 6D. Workshop | Add per-garment stage history, due dates, urgency and alteration links. GET work queues and order timelines. POST stage updates and corrections. | Bulk update mixed garments with clear per-item outcomes. Test skips against missing measurements, fabric and cancellation holds. Verify date changes, correction history and declined alterations. |
| 6E. Documents | Add authorised order confirmation, sheet and label views, PDF generation and garment-number lookup. | Print a family order and verify each wearer, redaction and A4 layout. Deny document access to an unrelated shopper or second shop. Recheck payment visibility after 7A. |
| 7A. Manual payments | Add tracking settings, deposit preferences, payment entries and correction links. POST receipts and corrections against an expected order revision. | Enter amount only, retry safely and correct a mistake. Race two final payments. Verify the balance never goes negative from payment entry. Toggle tracking off and on without losing history. |
| 7B. Fulfillment | Add fulfillment settings, address snapshots, garment allocations, fee approvals, pickup records and dispatch attempts. | Split delivery, reject dispatch while approval is pending, retry a failed delivery and confirm once. Verify outstanding balance warning, collector details, post-collection alterations and archive status. |
| 7C. Notifications | Persist recipient events, read state, preferences and an outbox. Authorise SignalR subscriptions and add inbox queries and read actions. | Combine ready events, retry failed email, prevent duplicate alerts and isolate recipients. Verify no payment alerts. Check manual call and WhatsApp actions. |
| 7D. Reporting | Add scoped dashboard queries and PDF/XLSX exports using the same calculations as order details. | Reconcile summaries and exports for date boundaries, corrections, discounts, partial cancellations, archived debts and disabled tracking. Verify exports are inaccessible to another tenant. |

### Engineering constraints

- Follow [architecture](architecture.md) and [coding standards](coding-standards.md). Extend the existing Commerce domain, Mediator handlers, thin endpoint groups, EF Core migrations and shared React session handling. Reuse current cart, customer, address and measurement flows.
- Derive shop and actor from the authenticated context. Scope reads, writes, files, exports and live updates to the shop and authorised user. Keep walk-in data private. Do not assume Phase 4 staff permissions exist.
- Preserve submitted values separately from current profiles and catalog records. Revalidate prices and availability server-side. Commit the order, purchased cart changes and history atomically. Protect retries and concurrent edits with request identifiers and revisions.
- Keep production, payment, cancellation and fulfillment states separate. A stage shortcut cannot bypass release checks. Preserve prior values and actors for corrections. Trigger notifications from committed changes.
- Test both a fresh database and an upgrade from Phase 2 with existing profiles, carts, shops and styles. Run unit, component, PostgreSQL integration and two-shop HTTPS browser journeys. Check mobile forms, keyboard focus, readable errors and print layouts.

## Acceptance tests for the clarifications

| Decision and module | Scenario and expected result |
| --- | --- |
| 101 · 6D | Try to skip directly to Ready with an undecided provider. Confirm customer supply and verify the block remains until receipt and required measurements are complete. |
| 102 · 6B, 7A, 7B | Upgrade a shop with a profile in centimetres and a populated cart. Verify preserved data, no inferred fabric terms, one settings prompt and no duplicate templates on retry. |
| 103 · 6C, 7A | Cancel ₦50,000 of ₦100,000 in garments with a ₦10,000 discount and no delivery fee. The revised total is ₦45,000. A ₦60,000 deposit request becomes ₦45,000. Recorded receipts of ₦50,000 trigger a ₦5,000 settlement warning. |
| 104 · 6D, 7A | Add a ₦5,000 alteration to a fully paid ₦50,000 order. Collect the alteration payment separately. Verify the original receipt and balance before and after payment. |
| 105 · 7D | Accept ₦100,000 in January and receive ₦40,000 in January and ₦60,000 in February. January closes with ₦60,000 owed. February shows zero new order value and zero closing balance. Check dashboard and exports across local midnight. |
| 106 · 6C, 7B | Fail delivery with the rider still holding the garment. Deny cancellation approval until return. On a retry, review the prior fee before adding another. |
| 107 · 7B | Decline a ₦5,000 fee at a delivery-only shop. Verify no pickup option and no dispatch. Accept a revised ₦3,000 fee and verify it replaces the original. Exercise free delivery and cancellation separately. |
| 108 · 6E | Print V1, correct a measurement and verify V2 is current. Reprint V1 with its superseded marking. Search using the number on the original sheet. Check current details, access denial and revision history. |
