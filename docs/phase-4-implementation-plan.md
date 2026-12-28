# Phase 4 implementation plan

The [121 decisions](phase-4-requirements.md) define the product scope. Deliver each step with database changes where needed, API authorization, a responsive interface and regression tests.

| Stage | Work | Verification before moving on |
| --- | --- | --- |
| 1 | Membership constraints, permission rules and owner activity history | Reject a second employment, allow customer memberships across shops, protect audit history and isolate activity by shop. |
| 2 | Staff invitations, verified email and membership lifecycle | Exercise concurrent acceptance, expiry, revocation, exit and rehire. Verify branded HTML and plain text with Mailpit. |
| 3 | Role assignments, overrides and staff access | Test every API permission, cross-shop denial, immediate restriction changes and role retirement. |
| 4 | Learners and supervision | Follow a learner through training, approval and acceptance or release. |
| 5 | Workshop assignments | Test solo work, assistants, blocked work, deadlines, overlapping stages and customer visibility. |
| 6 | Business dashboard | Reconcile live figures with Phase 3 reports, including when manual tracking is disabled. |
| 7 | Platform administrators and directory | Verify administrator separation and the last active Super Admin rule. |
| 8 | Support | Verify approval, read-only scope, expiry, revocation and owner-visible access history. |
| 9 | Plans and limits | Check enforcement at the business action and all existing-record exceptions. |
| 10 | Manual subscription payments and lifecycle | Exercise approvals, reversals, grace periods, prepaid pricing and plan changes. |
| 11 | Business controls, settings and launch | Rehearse suspension, closure and repeated commercial activation on empty and fictional data. |
| 12 | Acceptance | Map results to every decision, repeat Phases 1–3 regressions and independently review backend and mobile UI. |

## First implementation checkpoint

The first migration adds audit fields and a unique membership index for owners, managers and staff. Inactive employment still occupies the slot. Former employment must move out of the current membership role when the exit workflow is implemented. Preserve any customer relationship when doing so.

The initial staff permission rules combine role grants, explicit grants, restrictions, dependencies and allowed plan permissions. Staff role storage and enforcement across individual operations belong to stages 2 and 3. Existing owner-only operations remain restricted.

### Check the owner activity page

1. Apply the migration in a local test database using the [setup instructions](../README.md#local-setup-windows--powershell). Launch a test shop and sign in as its owner.
2. Open **Activity** in the backoffice. Confirm the launch appears and sign-in attempts do not.
3. Change a garment stage. Search for its order number under **Production** and verify the actor, time, garment number and previous and new stages.
4. Record a fictional manual payment and correct it. Under **Payments**, check both entries. Turn tracking off and confirm payment entries disappear. Turn it back on and confirm they return.
5. Check another shop and a customer account. Neither should see the first shop’s activity. Try the search and clear controls at phone width.

This first page covers business launch, membership activation and deactivation, production stage changes, manual payments, deposits, corrections and tracking changes. Future stages add their own events. Historical changes without audit entries are not reconstructed.

## Stage 2 staff walkthrough

Use a local shop, Mailpit and two browser profiles. Apply the staff migration first. Keep the owner signed in on one profile.

1. Open **Staff → Invite staff**. Enter a test email, choose **Cutter** and save. Check the **Invitations** tab and the shop name, colours and link in Mailpit.
2. Resend the invitation. Confirm the old link fails. In the second browser, open the new link and sign in or register with the invited email.
3. Request the code. Try a wrong code, then use the eight digits from Mailpit. Enter a work phone and accept. Check **My Business Membership** and the staff ID.
4. Refresh **All Staff** as the owner. Open the profile, save an internal note and check the employee cannot see it. Deactivate the employee and check their shop session stops working.
5. As the deactivated employee, open **My Business Membership → Leave business**. Confirm with the password and acknowledgement. Verify **Former Staff** and the owner's notification.
6. Invite the same person again. Check the staff ID stays the same and the old employment period remains in **Former Staff**.

Run the browser test only with a disposable database. It leaves fictional records in that database. Set `E2E_ISOLATED=1`, `E2E_MAILPIT=1` and `E2E_RESPONSIVE=1`, then run `npm.cmd run test:e2e -- staff.spec.ts --timeout=300000`. Override `E2E_BASE_URL` and `E2E_MAILPIT_URL` for alternate local ports.

Stage 2 records predefined roles. Delegated management and permissions follow in stage 3. Learner supervision and reassignment of unfinished work follow in stages 4 and 5.

### Open profile requirements

Track decisions 16, 17 and 20 before final acceptance. Personal name changes and verified email changes still need account settings. Employees can copy their phone at acceptance and upload a separate staff photo after joining. The personal account has no photo to copy yet.
