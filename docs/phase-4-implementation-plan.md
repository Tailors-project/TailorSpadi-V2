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

## Independent reviews

Backend and UI reviewers check each group before the next group starts. Record findings, fixes, retest results and any open decisions. A code review alone does not establish production readiness.

| After stage | Review focus |
| --- | --- |
| 3 | Review stages 1–3 together. Check staff invitations, role changes, overrides, access boundaries, audit history and mobile screens. Begin with the role management checkpoint and repeat after business operations are connected. |
| 6 | Check learners, production assignments, solo-tailor workflows and dashboard totals against the source data. |
| 8 | Verify administrator separation, support approvals, expiry and revocation. |
| 11 | Check plans, limits, manual subscription payments, lifecycle changes and launch controls. |
| 12 | Repeat independent backend and responsive UI reviews across all 121 decisions, with regression evidence for Phases 1–3. |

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

## Stage 3 staff access checkpoint

1. Sign in as the owner. Open **Staff → Roles & Permissions**. Create a role with **Edit Staff** and check that **View Staff** is included. Preview and confirm. Try to create a second role with the same name.
2. Give two employees the role. Check their staff IDs before confirming. Keep a second browser signed in as an employee.
3. Restrict **View Staff** for one employee. Grant **Edit Staff** again. Check the restriction remains selected and the preview lists the blocked actions. Confirm. Try opening Staff in the employee browser without signing out. The server should deny access immediately. The menu refreshes within ten seconds on an active tab.
4. Edit the shared role. Verify the preview lists both employees and distinguishes permissions retained through another role. Go back and verify nothing changed. Confirm and check **Activity**.
5. Invite another employee using the custom role. Archive it and choose a replacement. Check the employee and invitation counts, then confirm. The old link must fail. Copy the renewed link from **Invitations**. Restore the role and verify it is available for new assignments.
6. Delegate role assignment. Check the delegate can change eligible employees' roles but cannot manage themselves, edit shared roles, set overrides or grant access beyond their own. Check that employees never see private notes about themselves.

### First independent review

The backend and UI reviewers inspected the staff management changes and rechecked the fixes. The review covered this checkpoint only.

| Finding | Correction and verification |
| --- | --- |
| An employee with permission to read notes could see notes on their own directory record. | Exclude the viewer's own notes across employment periods. The PostgreSQL test checks the directory response. |
| Reassigning invitations left old links valid. Expired invitations could block a fresh invitation. | Rotate pending links and allow owners to cancel expired invitations. Test that the old link fails after reassignment. |
| Shared access changes could lose detail in the activity history. | Record gains and losses in separate entries when needed. Check a large role change under Activity. |
| A grant could silently clear a restriction. Duplicate role names could replace a role. | Keep restrictions until explicitly cleared. Reject name collisions and show blocked permissions in the preview. |
| Delegates lacked a way to assign roles. Similar employee names and long role names were difficult to distinguish. | Add role assignment on eligible profiles, include staff IDs and wrap long labels. |
| Leaving a preview could show an incorrect save message. | Show success only after confirmation. Exercise both buttons in the browser test. |

## Stage 3 business operations

Use two browser profiles, one for the owner and one for the employee. Keep the employee signed in while changing their access. The server checks permissions on each request. The employee screen refreshes on a live access-change notification and checks again every ten seconds while the tab is active.

1. Start with **Cutter**. Open an order URL copied from the owner screen. Expect a permission message. A cutter must not see the full workshop or customer directory.
2. Add **Receptionist**. Open Customers, add a walk-in customer and record measurements. Create a walk-in order. Check that the employee can open styles and prices but cannot edit the catalog, review online requests or apply a discount.
3. Record a fictional manual payment. Print the receipt. Verify the shop, customer, order number, amount and reference. Check that private notes and the rest of the screen are absent. No money moves through the application. The receptionist must not see payment correction or tracking controls.
4. Refresh the owner’s Staff page after the payment and reopen the employee under **Roles & Permissions**. Restrict **View Balances** while the employee is looking at the order. Confirm payments and receipt printing disappear without another sign-in. Refresh the page. They must stay hidden.
5. Remove the restriction and change the role to **Manager**. Review a request, manage quotes, change a production stage and check the workshop. Skip optional stages only when prerequisites are met. Check the order history for each skipped stage.
6. Open Reports. Check that the default manager sees order counts only, including in downloads. Grant **View Financial Reports** and confirm totals appear. Remove the grant and verify the totals disappear.
7. Restrict **View Customers**. Verify phone numbers and delivery addresses are absent from order details and history. A search using only the hidden phone number must not find the garment in the workshop.
8. Check another shop. The first shop's permissions must give no access there. Repeat at phone width and verify the navigation, order actions and receipt preview.

A payment changes the shop revision. If the owner sees “Access has changed” while editing permissions, refresh the owner’s page, reselect the employee and preview the changes again.

The second review identified address history, phone searches, cached details after access changes, custom permission prerequisites, urgency controls and print cleanup. Regression checks cover role changes, privacy and manual receipts. The automated browser test uses print media emulation without sending a job to a physical printer.

## Stage 4. Learners and supervision

Use fictional accounts in separate browser profiles. Test on a phone and a desktop. Decisions 23–27 cover these steps.

1. Invite a staff member with **Apprentice** and only **Learner**. Accept from the personal account. Check the Learner badge and the Apprentice filter in **All Staff**.
2. Open **Staff → Training**. The owner supervises by default. Set the start date, expected completion and specialization. An expected date in the past must leave training active.
3. Grant **Supervise Learners** to a regular employee. Assign them as primary supervisor. They should see only assigned learners. Remove the permission and verify oversight returns to the owner. Restore the permission for the next step.
4. Assign a task. Have the learner submit it. Return it with feedback, resubmit and approve it. Record skills and feedback. Check that the learner cannot see other staff, customer details or payments by default.
5. From All Staff, deactivate the apprentice. Check that training is suspended and shop access stops. Reactivate and check that progress is preserved. Removing an unfinished apprentice or leaving voluntarily records a withdrawal.
6. Have the supervisor recommend completion with an assessment. Return it with feedback, then try extending training after another recommendation. Each requires a fresh recommendation. The owner can approve directly when supervising.
7. Enter final skills and an assessment. Select a regular employment type and roles. Choose **Complete and offer employment**. Check that learner access ends immediately, the email arrives in Mailpit and **My Business Membership** shows the offer. Employment starts on acceptance. Confirm that the original staff ID, assessment and training history remain.
8. Repeat with other learners. Decline one offer and let another expire after seven days. Both should release the learner. The expiry worker checks every minute. Use **Complete and release** for a third learner. Check Former Staff, archived training and eligibility to join another business.
9. While the owner types an assessment, submit a task in the other browser. The owner should see a warning and be able to copy the draft before reloading.

Reviewers identified the need for a single completion decision, a visible offer, current workspace links and draft protection. The automated expiry test advances the stored deadline in a disposable database. The working assumption is that an active regular employee with **Supervise Learners** is qualified. The email gives the earliest start date and the personal account shows the date that applies if accepted today.

## Stage 5. Workshop assignments

Use fictional orders with two garments and separate browser profiles for the owner, cutter and tailor. Repeat on a phone. Decisions 31–36 and 41–57 cover these checks.

1. On an unassigned garment use the original production controls. Confirm missing measurements and outstanding customer fabric still prevent production. The owner can work alone or assign work to themselves.
2. Open **Workshop → Manage assignments**. Select an entire order, then an individual garment and then specific stages. Choose a cutter. Check that only cutting is eligible and that existing assignments remain unchanged unless replacement is selected.
3. Compare the primary and assistant workload counts with the assignments. Check due today, overdue and blocked work. Sort by workload. Add an eligible assistant and check that the team total still counts one task.
4. In **My Tasks** verify the notification, instructions, photos, fabric, measurements and deadline. Check that a cutter cannot see an unassigned order, contact details, prices or payments. A second business must have no access.
5. Assign sewing and fitting to a tailor. Check the waiting label and the notification when cutting finishes. Allow overlapping work on a second garment. Finish sewing before cutting and check customer tracking still shows cutting. Private notes, tasks and issues must stay hidden.
6. Report two blocking issues on one task, including a photo. Resolve one with a note. The task must stay blocked until both are resolved. Unrelated work should continue. An assistant can add a note and report issues but cannot complete the stage.
7. Request reassignment. Decline with a reason, then retry and replace or remove the requester. Verify notifications and history. Deactivate an employee and check unfinished work stays assigned. Remove the employee and check that unfinished primary work returns to the queue.
8. Set an urgent order, a high-priority garment and an explicitly normal task. Reset each to inherit and check the effective priority. Set a stage deadline and try a date after the garment date. Reschedule the garment earlier, review the affected dates, cancel and retry. Check staff notifications, unchanged completed tasks and private deadlines.
9. Record a fitting observation, return for corrections and finish again. Check that quality control and readiness require their own permissions. Verify that a skipped stage is recorded and no former employee regains access.

The five task stages are cutting, sewing, fitting, finishing and quality check. Readiness and handover remain separate controls. Learners can assist with cutting, sewing and finishing under an eligible primary worker. Stage 6 covers dashboard totals and role-specific landing pages. Subscription limits follow in stages 9–10.

### Stage 6. Business dashboard

The landing page uses the first permitted destination in this order — business dashboard, Orders, then My Tasks. The dashboard checks each permission on the server. A solo shop has no staff workload or assignment shortcuts. Turning off manual tracking keeps order value visible to authorized users and removes payment actions and summaries.

Accepted orders, order value and payments use the Phase 3 reporting period in business time. Completed orders use final handover. Outstanding balances are measured at period end. Deposits count the part of each manual receipt that covered the requested deposit. Corrections retain the original request. For older receipts without a snapshot, the last known request is used.

Pending approvals, overdue orders and workshop figures show current work. Ready garments awaiting pickup count as expected collections. Their displayed date is the garment deadline. Fittings use the task deadline or garment deadline. Scheduled deliveries count each active dispatch with an expected date once. Each assigned task counts once, with primary and assistant duties shown separately.

To verify, compare the dashboard with Reports for the same dates, open each figure and return via Workspace. Change a manual receipt in another session, then disable tracking. Confirm the dashboard updates, retains the period and hides the payment controls. Repeat on a phone with owner, manager, receptionist, production and learner accounts. The active dashboard refreshes on order events, on return and every 30 seconds. Refresh is also available manually.

## Stage 6 review checkpoint

Independent backend and UI reviews covered stages 4–6. Follow-up changes excluded ready garments from overdue counts, counted each dispatch once, preserved deposit requests, restored dashboard and task filters, and retained the last successful dashboard during transient failures. Access errors clear the figures.

Local checks covered 159 backend unit tests, 18 staff, workshop and payment integration tests, 43 backoffice tests and the production backoffice build. Three integration cases ran again after fixes. Browser checks covered onboarding, staff access, the solo dashboard, workshop assignments and learner conversion. Responsive layout checks used 11 browser widths from 320 to 1920 pixels. Physical-device testing and production sign-off remain separate.

## Stage 7. Platform administrators and directory

This checkpoint covers decisions 64, 69–71 and the directory, privacy and dashboard features of 65, 72 and 73 that have data sources today. The support and subscription sections follow in stages 8–10. Stage 11 adds business status changes. The next independent review covers stages 7 and 8 together.

| Access | Super Admin | Operations Admin | Support Admin | Subscription Admin |
| --- | --- | --- | --- | --- |
| Business counts, directory and owner contacts | Yes | Yes | Yes | Yes |
| Aggregate usage, including local storage | Yes | Yes | Yes | No |
| Administrator accounts, activity and failed email count | Yes | No | No | No |
| Platform categories and style gallery | Yes | No | No | No |
| Private business records through the directory | No | No | No | No |

Apply the PlatformAdministration migration before starting the API. Existing platform administrators become Super Admins. The original seed creates only the first administrator. Invitations require an unused email address under the existing unique identity rule. Opening the emailed link and setting a password verifies the address. The link expires after 24 hours. Resending invalidates the old link. Deactivation is reversible and archiving is permanent. Changes to account access end existing sessions.

Business registration dates use the original shop creation date. New registrations count completed shops created this business month. Customer counts combine active customer memberships and walk-ins across shops. Learners are counted separately from staff. Local storage totals cover catalog, staff and logo files. Providers without a byte meter show **Unavailable**. Failed email counts cover recorded SMTP failures and unavailable administrator delivery, without storing message content.

### Stage 7 checks

1. Open **Administration** as a Super Admin. Invite an Operations, Support or Subscription Admin using a new email. Verify the HTML and text message in Mailpit or use the development console link.
2. Resend and try the old link. Confirm it fails. Use the new link to create a password. Verify the same link fails a second time.
3. Sign in on the administrator page. Search for a shop by owner email, filter by status and open its profile. Check that returning restores the search and that private business records are absent.
4. Check the permissions table with each role. Try opening the administrator accounts page directly with a delegated account.
5. Keep a second session open. Change the role, deactivate, reactivate and archive the test account. Check that older sessions remain invalid and that administrator activity remains visible.
6. Verify self-deactivation and self-archiving are blocked. With one active Super Admin, try to demote that account. The action must fail.

Local verification passed 159 backend unit tests, 13 targeted PostgreSQL integration tests, seven administrator UI tests and two browser workflows. The production admin build passed with a bundle-size warning. The isolated browser check used a fresh database initialized from the generated migration script, local Mailpit and 11 simulated widths from 320 to 1920 pixels. The separate gallery regression used mocked API responses. Physical devices and external email delivery were outside this check.

## Stage 8. Support and temporary access

Decisions 65–68, 71–75 and 114 govern support. Owners use **Help & Support**. Super Admins and Support Admins use **Support requests** and the **Support** tab in each business profile. The dashboard shows requests awaiting a response and active access sessions. Operations and Subscription Admins have no support access. Administrator access changes end outstanding grants.

A ticket shares its conversation and attached screenshots. It grants no access to private records. Owner replies return a request to the support queue. Administrator updates notify the owner through the existing inbox and email. The public **Get help** form accepts requests without signing in. A verification link confirms the email before the request reaches support. Each administrator update sends a new conversation link. Replies use the secure form in that email link. The application does not ingest inbound SMTP replies.

For temporary access, the administrator gives a reason and the owner selects one or more areas and a duration of 30 minutes, one hour, four hours or 24 hours. The administrator can look up one record at a time within the approved area. There are no editing, export or download actions for these records.

| Approved area | Lookup |
| --- | --- |
| Orders | Order number for garments, status and deadlines |
| Customers and measurements | Walk-in phone or email, or order number for the measurements used by this business |
| Payments | Order number for manual receipts, order balance and alteration balances |
| Production | Order number for garment and task progress |
| Staff | Staff ID for role and work contact information |
| Business settings | The approved shop’s delivery, pickup and tracking settings |

The server enforces expiry and revocation on each read. Each successful lookup logs the administrator, area, record and time. An active screen checks access every five seconds and hides the record if it loses confirmation. The owner can inspect the history after access ends.

### Stage 8 checks

1. As an owner, open **Help & Support**, submit a request with a screenshot and note the reference. Confirm there is no access grant.
2. In another browser session, open **Support requests** as a Support Admin. Reply and change the status. Check that the owner receives the update and can reply.
3. Request access from the business profile. Decline it as the owner. Request it again, approve only **Business settings**, and check that other areas remain unavailable.
4. View settings, inspect **Records viewed** as the owner and revoke access. Confirm the record disappears and cannot be reopened. Repeat with another administrator and another shop.
5. From a signed-out login page, choose **Get help**. Check that the ticket stays out of the queue until email verification. Use the latest email link to reply.
6. Use the Docker Mailpit inbox for local delivery checks. Check the mobile layouts as well as desktop. Verify expiry, concurrent revocation and deactivation using the automated support tests.

## Stage 8 review checkpoint

Independent backend and UI reviewers inspected stages 7 and 8. The fixes serialize private reads with revocation and administrator changes, use corrected garment measurements, separate order and alteration balances and restore the working email link after failed delivery. The UI now clears protected data on either authorization error, prevents ticket changes from carrying over conversations, preserves unsent drafts and removes private views when access cannot be reconfirmed. Both reviewers confirmed their follow-up fixes by static inspection.

Ten distinct PostgreSQL integration checks passed across the administrator, migration and support suites. All 111 frontend tests passed across four workspaces. Both browser workflows passed on the isolated stack using Mailpit with layout checks at 11 simulated widths from 320 to 1920 pixels. These covered screenshots, conversation updates, approval, a single permitted area, owner history, revocation, public email verification, failed reply recovery and switching links. The frontend production builds passed with existing bundle-size and SignalR warnings. External email delivery and physical devices remain unverified.

## Stage 9. Plans and limits

Super Admins and Subscription Admins can open **Subscription plans**. The initial plans are Free, Starter, Professional and Enterprise. Paid prices start blank. The initial trial setting is 30 days on Starter. Each paid period has its own total price in naira and enabled setting. A blank allowance means unlimited. Zero prevents additions.

Saving a plan does not activate billing or begin a trial. Once activated, Free follows the latest settings. Paid periods use their saved terms. Administrators can apply higher allowances to current subscribers while preserving their lower prices, existing features and other limits. Owners see usage and comparison options under **Subscription**. Employees need **ViewSubscription**.

The database checks additions under a per-business transaction lock. A pending order consumes no allowance. Each accepted order counts once. An existing valid quotation can still become an order above the limit. Only the first quotation per design counts. Both counters use the business calendar month. Staff and learner slots are separate and invitations reserve neither. Returning to Free suspends employee access without ending employment. Upgrading leaves those accounts suspended for the owner to review.

Storage includes processed file sizes and embedded images. Changes to plan limits never delete records. This migration preserves first quotation dates. File size columns on older fixtures start at zero. Use fresh fixtures for storage checks. If existing shops with files will be retained at launch, reconcile their file sizes first. The style editor uses the existing 12-photo limit before launch and the configured allowance after activation.

### Stage 9 checks

1. Open **Subscription plans** as a Super Admin or Subscription Admin. Set a Starter price, enable the period, change a limit and save. Reload and confirm the values. Verify another administrator role cannot edit plans.
2. Open **Subscription** as an owner on a phone. Confirm the enabled price appears and that saving settings did not activate subscriptions. Check the layout at 320 pixels and on desktop.
3. Run the database tests in `PlanTests.cs`. The tests enable enforcement only in isolated databases. Check concurrent acceptance, monthly resets, existing quotations, protected paid terms, storage warnings, staff suspension and the published style limit.
4. Use `tests/browser/plans.spec.ts` on the isolated seeded stack with Mailpit. It saves settings and checks the owner comparison page across the responsive width set.

The 16-test PostgreSQL run passed. A follow-up run passed both the updated plan limit test and the existing catalog publication test. The frontend suite passed 111 tests. All production builds passed with existing bundle size and SignalR warnings. The isolated browser test passed at 11 simulated widths from 320 to 1920 pixels before the final upgrade link and photo editor changes. Those UI changes passed the backoffice build. Active subscription screens and physical devices still need walkthroughs at launch rehearsal.

## Stage 10. Manual subscription payments and lifecycle

Owners transfer money through their bank. TailorSpadi records the reference, optional receipt, receiving account, selected price and terms. A Super Admin or Subscription Admin checks the bank statement and approves or rejects the submission. Customer payment tracking remains separate. Reversals and cancellations do not move money. Arrange any refund separately.

The new schema does not activate subscriptions. Stage 11 supplies the commercial launch controls and complimentary access for eligible businesses. Before launch, Super Admins can set up bank accounts in **Subscription payments** and authorized administrators can configure prices under **Subscription plans**.

### What to check

Use an isolated activated test shop, fictional bank details and Mailpit. Use separate owner and administrator sessions. Never make a real transfer.

1. As Super Admin, add a bank account and choose a primary account. Enable monthly pricing on Starter and Professional. Confirm an inactive account is hidden from the owner.
2. As owner, open **Subscription**, review the free trial and start it. Check the dashboard countdown. Extend it as Subscription Admin with a reason. Verify the new expiry and activity record.
3. Select a plan and billing period. Copy the receiving account, submit a unique test reference and optionally attach a receipt. The dashboard should show **Payment verification pending**. Current benefits should stay in place.
4. In **Subscription payments**, open the pending business and compare the amount, reference, bank and proof. Change the bank details and confirm the submission still shows the original account. Reject with a reason, resubmit and approve. Check the owner history, inbox and Mailpit.
5. Check the subscription dashboard totals and the plan and status filters in **Business directory**. A Subscription Admin can review payments. Only a Super Admin can edit accounts or preview and confirm a reversal.
6. Approve an early renewal and change the plan price. Verify the upcoming period keeps its original terms. For an immediate upgrade, confirm the difference due and verify approval keeps the previous expiry.
7. Schedule a change or cancellation, then withdraw it. Let a cancellation reach expiry and verify the shop returns to Free. Confirm existing records remain available.
8. Preview a reversal and check which plan and upcoming periods remain. Confirm with a reason. Verify the original approval, linked reversal, access, subscription totals and owner notifications.

### Timing and implementation choices

- The subscription worker checks due records every minute. Trial reminders are due at 7, 3 and 1 day. Paid reminders are due at 14, 7, 3 and 1 day. Billing emails use TailorSpadi branding with a plain-text alternative and are independent of customer order email preferences.
- An early renewal starts at the paid boundary. A pending renewal preserves the previous paid terms for up to three more days. Approval during grace uses the original boundary. After grace, approval starts a new period. Calendar months use the business time zone and clamp to the last valid day.
- Immediate upgrades compare prices for the same billing duration. The calculation uses remaining business calendar days divided by total days in the period and rounds the price difference to the nearest kobo. A submitted amount is checked again on the server. An expired upgrade needs manual resolution.
- One submission per business can await verification. Transfer references are unique across pending and approved payments. A rejected reference can be corrected and resubmitted. Proof accepts PNG, JPEG or WebP up to 2 MB.
- A paid change at renewal still requires payment approval. A scheduled change can be withdrawn before payment submission. Approved prepaid periods retain their purchased terms. The administrator overview counts periods ending within 14 days without an approved successor as expiring.

### Stage 10 verification

Run `BillingTests` with PostgreSQL for date changes, trial reminders, role separation, payment review and reversals. Run `tests/browser/plans.spec.ts` before activation. Run `tests/browser/billing.spec.ts` with the isolated seeded admin, Mailpit, Starter monthly pricing and `E2E_BILLING=1` on an activated test fixture. Set `E2E_RESPONSIVE=1` for all 11 simulated widths.

The database regression run passed 18 checks across billing, plans, platform administration and migrations. Seven focused billing tests passed after the final changes, including a new leap-year month-end, reminder and cancellation test. This covers 19 distinct database checks. Both affected frontend workspaces built successfully with existing bundle and SignalR warnings. All 111 frontend tests passed.

The isolated browser checks passed before and after test activation. The walkthrough covered bank setup, trial start, submission, approval, reversal, restored trial access and a TailorSpadi HTML email in Mailpit. The layout checks used 11 simulated widths from 320 to 1920 pixels. The later dashboard totals and directory filters passed API and build checks. Their UI still needs a walkthrough. External delivery and physical devices remain unverified.

## Stage 11 business controls and launch

Use an isolated database, Mailpit and fictional bank details for this walkthrough. Commercial activation is permanent. Deploying the migration alone leaves subscriptions inactive.

1. In **Platform settings**, save an announcement, payment instructions and the support categories. Verify the public home and a support form. Enable maintenance, check public access and turn it off from the admin console.
2. Configure a paid price and an active primary bank account. Check the launch summary and confirm activation. Repeat the API request and check that the original end date remains unchanged. Run this once with no shops and once with existing shops. Only businesses marked eligible at migration receive the 30-day Professional grant. Their trial remains available.
3. In **Business directory**, open a shop and select **Controls**. Suspend it with a category and reason. Check Mailpit and the generic storefront message. Sign in on the main site as the owner, read the explanation and submit an appeal. Check another account cannot see it.
4. Reactivate with a reason. Check that old sessions fail and a fresh sign-in works. Repeat with a scheduled end time. Confirm that the subscription end date has not moved.
5. In the shop's **Business settings**, review pending work and manually tracked balances. Resolve pending work and request closure. Check that only a Super Admin can approve closure. Verify the shop address stays reserved and that the former owner can start a new business. No refund or payment is initiated.
6. In **Audit history**, search for the business and filter by category. Verify the actor and date. Check that private order and payment details stay out of the directory.

Run `ControlTests` with the migration, billing, plan and tenant status tests. For the browser walkthrough use `tests/browser/controls.spec.ts` on a fresh isolated fixture with `E2E_CONTROLS=1`, `E2E_ISOLATED=1`, a seeded administrator and `E2E_RESPONSIVE=1`. The browser test activates the fixture and closes its test business.

### Review of stages 9–11

Independent backend and UI reviewers identified issues with staff access at launch, production permissions, accepting offers during suspension, audit visibility, pending transfers at closure, platform email branding, billing forms after price changes, public maintenance screens and mobile layout. The fixes preserve historical transactions and require manual reconciliation of any unverified transfer when a business closes.

The supported market remains Nigeria and NGN. The time zone is editable. Changing country or currency would also require changes to address validation, transaction handling and reporting. Physical devices and external mail delivery remain outside these local checks.

### Stage 11 verification

All 21 targeted PostgreSQL tests and 111 frontend tests passed. All three web apps built successfully. The isolated browser walkthrough passed activation, suspension, appeal, manual reactivation, voluntary closure and audit search. It checked horizontal fit at 11 simulated widths from 320 to 1920 pixels. Mailpit captured four business access messages with mobile HTML and action links. The scheduled reactivation and empty and repeated launch checks ran at the API level. Only the disposable environment was activated.

## Stage 12 acceptance

The [acceptance audit](phase-4-acceptance-audit.md) maps all 121 decisions, records the independent backend and mobile UI reviews, and separates initial results from reruns. Six decisions remain partial. Production sign-off remains open.

## Stage 13 — close the six acceptance gaps

Use [C1–C15](phase-4-requirements.md#stage-13-clarifications) alongside the original decision IDs. Commit each batch separately.

| Batch | Deliverable |
| --- | --- |
| 13A | Identity, employment and private photos (C1–C6) |
| 13B | Storage accounting and reconciliation (C7–C8) |
| 13C | Regional settings and formatting (C9–C10) |
| 13D | Premium access, upgrades and usage alerts (C11–C15) |
| 13E | Independent backend and responsive UI reviews, fixes and repeat checks |
| 13F | Regression tests, mobile walkthrough and acceptance audit against both sets of decisions |

### Implementation record

- 13A (`74e4d17`) adds account editing, verification, independent photos and the PersonalProfiles migration.
- 13B (`9f2460c`) adds the StorageVerification migration, the daily check, Super Admin retry and a shared storage total. Only referenced business media count. Accepted designs use the order copy.
- 13C (`81f6c88`) shares formatting and uses the platform time zone. Keep the zone as an IANA identifier supported by the browser and server.
- 13D and review corrections (`1a17a90`) add the UsageAlerts migration, thresholds, locked feature explanations and qualifying offers. Paid access continues to require manual review.
- 13E (`03a618a`) isolates each account notification timeout and converts optional local suspension deadlines through BusinessTime.
- 13F uses the [acceptance audit](phase-4-acceptance-audit.md) and [QA guide](phase-4-testing-guide.md). Preserve the Stage 12 evidence separately from current results.

Apply all three migrations in order before starting the updated API. On a staging copy, run storage verification and review outstanding records before activating commercial plans. Verify mail delivery in the local catcher. Never enable the development console email preview in production.
