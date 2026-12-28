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
