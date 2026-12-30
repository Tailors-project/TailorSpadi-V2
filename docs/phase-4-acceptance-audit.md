# Phase 4 acceptance audit

**Hold production sign-off.** This review uses the [121 agreed product decisions](phase-4-requirements.md) and the [implementation plan](phase-4-implementation-plan.md). Independent backend and mobile UI reviewers assessed commit `b7b7f93`. The table includes subsequent corrections and identifies the evidence for each decision.

**Reviewed** means the reviewers found implementation or test evidence. It does not mean every scenario passed a live test. **Partial** identifies missing behaviour or a check that still needs evidence. A passing automated test never overrides a known functional gap.

## Release decisions

The review covers 121 decisions. Of these, 115 have implementation evidence without a known outstanding product gap and six are partial. The six partial decisions are 16, 17, 20, 99, 115 and 120.

- **Staff self-service and invitations (16, 17, 20).** Add personal name editing, verified email changes and an optional personal photograph. Copy the work phone and photo only when requested at acceptance. Check that later changes stay separate.
- **Usage (99).** Reconcile byte counts for pre-existing files and verify quota boundaries on a migrated shop. No production data was provided.
- **Regional settings (115).** Date calculations in some web screens still assume Lagos. Keep the time zone at Africa/Lagos until all clients and reports use the same configured time zone. Country and currency remain limited to Nigeria and NGN.
- **Plan restrictions (120).** Show an upgrade option to the owner before they attempt an excluded action. Verify that the employee view hides it.

## Changes during acceptance

- Restored public metadata and unknown-route responses when the database is unavailable. Updated model and logo-storage tests to reflect current entities and service lifetimes.
- Enforced Production permissions on all five workshop stages. Pending reassignment requests must be resolved before completion. A reversal that leaves future prepaid access can no longer create overlapping paid periods.
- Collapsed usage cards on the dashboard and protected a newly opened measurement editor from an earlier save callback. A failed document refresh hides the page until retry while keeping the selected reprint version.
- Updated older walkthroughs for mobile navigation, branded order mail and isolated cleanup. The database and browser checks use fictional accounts, manually recorded amounts and local Mailpit.

## Verification

| Check | Result and limits |
| --- | --- |
| Backend unit tests | 159 passed. |
| Database and API regression | The broad run passed 136 of 149. It reported 13 failures and a database collection cleanup timeout. The overlapping targeted run passed 66 of 71. Both runs included changes in progress. |
| Isolated rerun | All 23 passed on the updated build, including every previously failing case and the additional upgrade rehearsal. The combined reports show a passing result for each of 150 distinct integration cases. A single uninterrupted full run on the final commit is still needed. |
| Web workspaces | All 111 tests passed. The updated backoffice and storefront production builds passed with existing bundle warnings. The admin build was unchanged from Stage 11. |
| Browser walkthroughs | 21 of 28 pre-activation checks passed initially. All seven failures passed on rerun. The two commercial scenarios also passed, for 30 distinct scenarios. Earlier runs used the Stage 11 build. Affected workflows were checked again after fixes. |
| Migration | PhaseFourUpgradeTests used fictional records in a disposable database, rolled back to the final Phase 3 migration and applied the upgrade twice. It checked ownership, address, branding colour, measurement settings, order data, manually recorded payment history, eligibility and fresh owner access. No commercial activation occurred during migration. |

### Mobile walkthrough and retest

The browser suite used Edge with mobile layouts and touch emulation where configured. Layout checks sampled 320, 360, 375, 390, 412, 430, 768, 1024, 1280, 1440 and 1920 pixels. The width assertions detect horizontal overflow at selected checkpoints. They do not certify every screen on physical devices.

| Workflow | Evidence in `tests/browser` |
| --- | --- |
| Registration, onboarding, shop setup and navigation | onboarding, logo-colours, platform-landing, shop-publication, style-gallery and backoffice-sidebar |
| Customer measurements, profile versions, catalog and cart recovery | audit-profile, phase-two, cart-recovery and sign-in-delay |
| Custom quotes, garments, approvals, walk-ins and production | custom-work, audit-custom-work, audit-orders and orders |
| Pickup, alterations, manual payments, reports, document history and PDF retry | audit-pickup, orders and audit-orders |
| Staff invitation, role changes, learners, assignments and solo dashboard | staff |
| Admin invitations, directory, support and access approval | administration and support |
| Plan configuration, trial, transfer verification, reversal, activation, suspension, appeal and closure | plans, billing and controls |

The local API initially failed to seed an administrator during a PostgreSQL connection timeout. The disposable API used a 60-second connection timeout for the retry. Production configuration was unchanged. The test helper now targets the isolated Mailpit inbox and avoids cleanup against the default database. Only the disposable stack was activated and it was removed after testing.

Before release, close the six partial decisions and repeat the full suite on the release candidate without competing database jobs. Include a direct stage-skip and reassignment notification check and verify paid-dashboard placement on a phone. Mailpit covers local delivery. External inbox delivery and physical devices remain unverified.

## Staff and learners

| Decision | Product rule | Status | Evidence and remaining checks |
| --- | --- | --- | --- |
| 1 | Predefined and custom roles | Reviewed | StaffRole.Defaults defines the shop roles. RoleManagement.ChangeAsync reserves Business Owner and restricts shared role editing to owners. |
| 2 | Multiple roles and individual permissions | Reviewed | StaffRole.Effective passes all assigned roles, grants and restrictions to Permissions.ResolveStaff. StaffTests covers restrictions after a role change. |
| 3 | One business at a time for staff | Reviewed | RespondToInvitation takes LockOnboardingAsync and checks HasBusinessAffiliationAsync. TenantMembershipConfiguration enforces a unique business affiliation. |
| 4 | Business ownership and employment | Reviewed | RespondToInvitation and onboarding check existing ownership and employment before creating a new affiliation. |
| 5 | Staff invitations | Reviewed | StaffInvitations issues a link for assigned roles. RespondToInvitation requires a signed-in platform account and a pending invitation. |
| 6 | Verify the invited email address | Reviewed | RespondToInvitation matches normalized email and validates a time-limited mailbox code with a five-attempt limit before acceptance. |
| 7 | Invitation expiry | Reviewed | StaffInvitations sets seven-day expiry. ExpiredInvitationRequiresResendAndDeclineClosesTheNewLink exercises expiry and replacement. |
| 8 | Invitation management | Reviewed | StaffInvitations handles edit, cancellation and resend. InvitationView supplies status and dates and renewed links replace the old identifier. |
| 9 | Delegated staff management | Reviewed | StaffAccess.CanAssign excludes staff management privileges. RoleManagement rejects self-assignment, delegated overrides and effective additions outside the caller’s access. |
| 10 | Staff deactivation and reactivation | Reviewed | StaffMemberships toggles membership and rotates the session without releasing work. WorkBoard excludes inactive workers from new assignments. |
| 11 | Removal and former staff | Reviewed | StaffMemberships.EndAsync closes employment and restores prior customer status. WorkLifecycle.ReleaseAsync removes unfinished assignments. |
| 12 | Voluntary exit | Reviewed | StaffMemberships checks the personal account password, notifies the owner, records voluntary exit and calls EndAsync. |
| 13 | Personal business membership page | Reviewed | MyMembership filters by the current platform account and open employment, returning business, logo, roles, status and joined date even after deactivation. |
| 14 | Rehiring a former employee | Reviewed | RespondToInvitation creates a new employment with the original staff ID and the new invitation’s roles, leaving historical grants behind. |
| 15 | Staff profile information | Reviewed | StaffProfile combines identity and employment metadata. StaffEndpoints maps staff photo handlers and StaffMemberships limits access to sensitive fields. |
| 16 | Staff profile access and self-service | Partial | StaffMemberships protects internal notes and emergency contacts. Personal name editing and verified email changes are missing, as noted in phase-4-implementation-plan.md line 65. |
| 17 | Personal account and staff profile | Partial | Membership.tsx copies the personal phone once. StaffPhoto stores work photos separately but a personal photo cannot be copied at acceptance. |
| 18 | Staff IDs | Reviewed | RespondToInvitation reuses the prior shop and user StaffId or increments LastStaffNumber with four-digit formatting. |
| 19 | Permanent staff ID prefix | Reviewed | RespondToInvitation initializes Tenant.StaffPrefix only once and reuses it after renames. |
| 20 | Invitation and acceptance fields | Partial | StaffInvitations and RespondToInvitation validate roles, email, employment type and work phone. Staff photo upload is available only after joining. |
| 21 | Invitations from multiple businesses | Reviewed | CancellationAndAcceptingAnotherBusinessCloseOutstandingLinks covers competing invitations. RespondToInvitation closes other pending invitations after acceptance. |
| 22 | Duplicate invitations within a business | Reviewed | StaffInvitations checks current and expired invitations and existing active or deactivated memberships before issuing a new invitation. |
| 23 | Learners and apprentices | Reviewed | StaffRole.Valid restricts apprentices to Learner. Training stores plan, skills and status. StaffMemberships handles suspension and withdrawal. |
| 24 | Learner supervision | Reviewed | LearnerManagement.SupervisorsAsync selects active qualified staff and resolves the owner fallback. Training.Update restricts feedback, task review and recommendation. |
| 25 | Training completion | Reviewed | Training.Update supports return, extension and owner approval with an assessment. OnlyTheAssignedSupervisorCanRecommendAndOnlyTheOwnerCanComplete covers authority. |
| 26 | Required decision at training completion | Reviewed | LearnerManagement.ChangeAsync combines completion with release or offer, removes learner access and releases unfinished work in one save. |
| 27 | Employment offer after training | Reviewed | LearnerManagement and OfferExpiry enforce seven days, acceptance or release. StaffMail.Offer shows the earliest start and employment begins on acceptance as documented. |
| 28 | Staff Management page | Reviewed | StaffMemberships projects active, deactivated and former staff and invitations. Staff.tsx consumes these lists and RoleManagement supplies access controls. |

## Roles and permissions

| Decision | Product rule | Status | Evidence and remaining checks |
| --- | --- | --- | --- |
| 29 | Manager default permissions | Reviewed | StaffRole.Defaults and Permissions.Requires give Manager operational and manual receipt permissions while withholding corrections, financial reporting and staff management. |
| 30 | Receptionist default permissions | Reviewed | Receptionist defaults include measurements, walk-ins, receipts and handover. StaffTests.DelegationSeparatesPaymentsAndReportsAndRechecksAnExistingSession checks delegated access. |
| 31 | Cutter default permissions | Reviewed | WorkBoard.ReadAsync limits personal results to eligible assignments and projects garment details. StaffTests checks that customer name, phone and price are absent. |
| 32 | Tailor/Sewer and Finishing Staff default permissions | Reviewed | Worker.Eligible checks sewing, finishing and fitting separately. WorkActions requires eligible assignment or stage management for progress. |
| 33 | Quality checks and readiness for collection | Reviewed | Workshop and WorkBoard distinguish QualityChecks and MarkReady. WorkLifecycle checks unfinished source stages before advancing. |
| 34 | Fitting | Reviewed | ManageAssignedFittings applies to assigned work. WorkActions requires primary responsibility or stage authority for correction and completion. Measurements are separately controlled. |
| 35 | Skipping production stages | Reviewed | Workshop checks SkipStages, measurement and fabric prerequisites and records skipped stages with actor, time and optional reason. |
| 36 | Permission changes during active sessions | Reviewed | SessionValidator recomputes current access on each protected request. StaffEndpoints sends AccessChanged and StaffTests exercises an existing session. |
| 37 | Preview and confirm shared role changes | Reviewed | RoleManagement computes before and after effective permissions and checks shop version and confirmation. RolePreviewRequiresConfirmationAndRestrictionsApplyToTheCurrentSession covers the flow. |
| 38 | Retiring and restoring roles | Reviewed | RoleManagement checks pending offers and resolves affected employees and invitations. RetiringCustomRoleRequiresReplacementAndRenewsPendingInvitations covers replacement. |
| 39 | Permissions management screen | Reviewed | RoleManagement exposes permission dependencies and previews. StaffRoles.tsx provides the permission editing interface. Mobile appearance requires separate UI verification. |
| 40 | Permission dependencies | Reviewed | Permissions.Requires and ResolveStaff apply dependencies and individual restrictions. RoleManagement previews resulting effective changes. |

## Assignments and production

| Decision | Product rule | Status | Evidence and remaining checks |
| --- | --- | --- | --- |
| 41 | Flexible work assignment | Reviewed | WorkActions.ChangeAsync validates bulk garment and stage targets, active employees and shop-scoped accepted orders. It leaves roles unchanged. |
| 42 | Partial assignment by permission | Reviewed | WorkBoard supplies eligible stages. WorkActions skips ineligible targets and preserves existing primaries unless Replace is explicitly set. |
| 43 | Primary assignee and assistants | Reviewed | WorkStep stores one primary and an assistant set. WorkActions permits contributions but restricts completion to the primary or authorized stage management. |
| 44 | Automatic assignment | Reviewed | WorkActions assigns immediately, adds a notification and supports issues and reassignment requests without an acceptance step. |
| 45 | My Tasks dashboard | Reviewed | WorkBoard returns personal tasks, dates, priorities, permissions and garment details. Tasks.tsx provides filtering and ordering. |
| 46 | Optional production stage deadlines | Reviewed | WorkActions rejects deadlines later than garment completion. WorkBoard falls back to the garment date and keeps task overrides private. |
| 47 | Task deadlines when a garment is rescheduled | Reviewed | WorkLifecycle.Dates and RescheduleAsync preview changed unfinished deadlines, require confirmation and notify affected participants. |
| 48 | Production priorities | Reviewed | WorkActions accepts Urgent, High and Normal at three levels. OrderRequests omits internal urgency from the customer projection. |
| 49 | Priority inheritance | Reviewed | WorkBoard resolves task, garment, order and default in order. Null resets inheritance while explicit Normal remains effective. |
| 50 | Reporting production issues | Reviewed | WorkActions validates issue categories and optional photos, stores the issue on its own WorkStep and notifies management. |
| 51 | Resolving production issues | Reviewed | WorkActions checks reporter or assignment authority and requires a resolution note. WorkStep.Blocked stays true until all blocking issues are resolved. |
| 52 | Reassignment requests | Reviewed | WorkActions.cs and WorkLifecycle.cs guard completion while a request is pending. StaffTests verifies refusal, reasoned decline and subsequent access. The service notifies the requester. |
| 53 | Workload visibility during assignment | Reviewed | WorkBoard provides worker eligibility, roles, skills and participant IDs with stage dates and status for workload calculations. |
| 54 | Workload calculation | Reviewed | Dashboard excludes cancelled, fulfilled and finished work, counts a stage once and expands primary and assistant participants for details. StaffTests checks no double count. |
| 55 | Production sequence and exceptions | Reviewed | WorkPlan.Waiting and WorkActions enforce sequence and overlap. Workshop and WorkBoard now require Production for all five stages. PlanTests checks custom permissions. |
| 56 | Customer tracking during overlapping production | Reviewed | WorkPlan.VisibleStage chooses the earliest unfinished stage. WorkActions emits public stage changes only when that value changes and keeps issues in WorkJson. |
| 57 | Optional staff assignments | Reviewed | Workshop accepts unassigned orders. WorkLifecycle.MoveAsync supports legacy garments with no plan and WorkBoard includes owner self-assignment. |

## Business dashboard

| Decision | Product rule | Status | Evidence and remaining checks |
| --- | --- | --- | --- |
| 58 | Business dashboard contents | Reviewed | DashboardHandler checks section permissions and tracking. DashboardReconcilesManualReceiptsAndHonoursTrackingAndDates covers tracking disabled and solo businesses. |
| 59 | Dashboard date filters | Reviewed | DashboardHandler reuses ShopReport.Dates and ReportTotals while computing live overdue orders, pending approvals and blocked tasks outside historical totals. |
| 60 | Dashboard links and filters | Reviewed | DashboardHandler returns detail rows for the selected figure and period and suppresses order links without ViewOrders. UI navigation requires separate verification. |
| 61 | Landing pages after sign-in | Reviewed | Workspaces.tsx checks Dashboard, Orders then My Tasks. StudioSidebar.tsx guards routes. |
| 62 | Mobile business dashboard | Reviewed | Subscription.tsx now collapses usage on the dashboard. Dashboard.tsx orders quick actions, attention items and summaries. Recheck on a paid shop at 360 px. |
| 63 | Live dashboard updates | Reviewed | Dashboard.tsx handles manual, focus and periodic refresh and keeps figures on transient errors. Notifications.tsx listens for DashboardChanged. |

## Administration and support

| Decision | Product rule | Status | Evidence and remaining checks |
| --- | --- | --- | --- |
| 64 | Predefined platform administrator roles | Reviewed | Admin App.tsx gates administrator, subscription and support routes by role. Accounts.tsx lists four roles. |
| 65 | Business privacy and temporary support access | Reviewed | Directory.tsx shows business summaries. SupportTests.cs OrderScopeDoesNotRevealOtherAreasOrOtherBusinesses checks private record separation. |
| 66 | Temporary support access duration | Reviewed | SupportAccess.tsx exposes 30, 60, 240 and 1440 minute grant options. |
| 67 | Scoped support access and accountability | Reviewed | SupportAccess.tsx handles reason, areas, revocation, record history, expiry and stale grant checks. |
| 68 | Eligibility to request temporary business access | Reviewed | AdminDirectory.cs limits support capability to Super and Support. Admin App.tsx gates the support routes accordingly. |
| 69 | Platform administrator invitations | Reviewed | Accounts.tsx offers invite, resend, cancel and password creation. PlatformAdministrationTests.cs covers link rotation and expiry. |
| 70 | Platform administrator sign-in | Reviewed | AdminLogin in admin App.tsx uses email and password only. |
| 71 | Platform administrator account management | Reviewed | Accounts.tsx hides self-deactivation and archiving. PlatformAdministrationTests.cs covers concurrent demotions and revoked sessions. |
| 72 | Platform administrator dashboard | Reviewed | Directory.tsx Dashboard renders business, usage, subscription and operational metrics according to the returned capabilities. |
| 73 | Business directory and profiles | Reviewed | Directory.tsx includes search, plan, registration, status and location filters and permission-based profile tabs. |
| 74 | In-app support requests | Reviewed | Support.tsx supports categories, screenshots, statuses and conversation history. support.spec.ts covers owner and administrator correspondence. |
| 75 | Public support form | Reviewed | PublicSupport.tsx uses email verification and token-scoped replies. SupportTests.cs covers mailbox verification and link rotation. |

## Subscriptions

| Decision | Product rule | Status | Evidence and remaining checks |
| --- | --- | --- | --- |
| 76 | Subscription model | Reviewed | Plans.tsx and PlanCatalog.cs define Free, trial selection, paid and custom terms. |
| 77 | Owner-initiated free trial | Reviewed | Backoffice Billing.tsx shows a one-time owner trial with duration, features and expiry explanation before activation. |
| 78 | Default trial duration | Reviewed | PlanCatalog.cs defaults TrialDays to 30. Plans.tsx permits changing future trial length. |
| 79 | Trial extensions and expiry reminders | Reviewed | Subscriptions.tsx handles extensions. SubscriptionLifecycle.cs defines 7, 3 and 1 day reminders. PeriodSummary displays days remaining. |
| 80 | Trial features and usage limits | Reviewed | Plans.tsx selects a future trial plan. Billing.cs reads trial terms when starting a trial. |
| 81 | Initial subscription plans | Reviewed | PlanCatalog.cs seeds Free, Starter, Professional and Enterprise. Plans.tsx supports additional plans. |
| 82 | Subscription billing periods | Reviewed | Plans.tsx offers 1, 3, 6 and 12 month prices and custom periods. PlanManagement.cs validates amounts. |
| 83 | Manual subscription payment verification | Reviewed | billing.spec.ts covers manual transfer reference, bank and administrator review. TransferHistory shows rejection reasons. |
| 84 | Access during subscription payment verification | Reviewed | PeriodSummary shows pending verification and grace. BillingTests.cs RenewalGraceEndsAfterThreeDays covers the expiry boundary. |
| 85 | Subscription start and renewal dates | Reviewed | Billing.Offers and Approve now queue renewals after protected prepaid periods even if the current receipt was reversed. BillingTests covers that gap. |
| 86 | Mid-subscription upgrades | Reviewed | Billing.tsx distinguishes immediate prorated upgrades and renewal offers. BillingTests.cs checks retained expiry. |
| 87 | Scheduled downgrades | Reviewed | Billing.tsx Schedule compares feature and allowance changes, explains retained benefits and offers withdrawal. |
| 88 | Usage above plan limits after downgrade or trial expiry | Reviewed | Subscription.tsx shows over-limit amounts and remaining usage. PlanTests.cs covers continued access to existing records. |
| 89 | Configurable plan limits | Reviewed | Plans.tsx edits numeric, zero and unlimited limits. Subscription.tsx lists usage, photo allowance and upgrade link. |
| 90 | Monthly order allowance | Reviewed | PlanUsage.cs counts accepted orders by review month. PlanTests.cs covers concurrent use of the last order slot. |
| 91 | Customer checkout at the monthly order limit | Reviewed | PlanEnforcement.cs applies the cap to acceptance and routes limit notices to the owner, leaving submitted orders pending. |
| 92 | Monthly custom design request allowance | Reviewed | PlanUsage.cs counts FirstQuotedAtUtc. PlanTests.cs exercises first quotations and revisions. |
| 93 | Existing quotations at the monthly order limit | Reviewed | PlanTests.cs FirstQuotesCountOnceAndValidOffersSurviveTheOrderCap covers existing quotations. PlanEnforcement.cs notifies owners. |
| 94 | Separate staff and learner allowances | Reviewed | PlanUsage.cs separates apprentices from active employees. PlanTests.cs checks capacity at acceptance. |
| 95 | Initial staff and learner allowances by plan | Reviewed | PlanCatalog.cs seeds staff and learner pairs 0/0, 2/2, 10/10 and custom Enterprise limits. |
| 96 | Initial monthly order and quotation allowances | Reviewed | PlanCatalog.cs seeds monthly order and quotation pairs 20/5, 100/50, 500/200 and configurable Enterprise limits. |
| 97 | When plan changes take effect | Reviewed | PlanManagement.cs NotifySubscribers preserves purchased terms and selectively increases allowances. Plans.tsx exposes opt-in. |
| 98 | Initial published style and photo allowances | Reviewed | PlanCatalog.cs seeds style/photo pairs 10/3, 50/5 and 200/8. PlanTests.cs covers unpublishing. |
| 99 | Initial storage allowances per business | Partial | PlanCatalog seeds the storage limits. Reconcile older media whose stored size is zero before using quotas on an existing installation. |
| 100 | Storage optimization and enforcement | Reviewed | Subscription.tsx shows used and remaining storage and upgrade path. PlanTests.cs covers excess uploads and PlanEnforcement.cs handles warnings. |
| 101 | Unlimited customer records by default | Reviewed | PlanCatalog.cs defaults customer limits to null. Plans.tsx allows setting an explicit maximum. |
| 102 | Default features by subscription plan | Reviewed | PlanCatalog.cs defines core, team and full feature sets. Subscription.tsx shows the comparison. |
| 103 | Premium features after a downgrade | Reviewed | PlanUsage.cs filters report permissions. RoleManagement.cs guards new grants. StaffRoles.tsx retains permission management. |
| 104 | Staff and learner access on return to Free | Reviewed | PlanTests.cs StaffCapacityIsCheckedAtAcceptanceAndFreeSuspensionSurvivesAnUpgrade checks retained suspension after upgrading. |
| 105 | Existing businesses at subscription launch | Reviewed | PlatformSettings.tsx displays eligible businesses and 30-day Professional terms. ControlTests.cs checks a single launch period. |
| 106 | Subscription pricing before launch | Reviewed | PlanCatalog.cs seeds no paid prices. Billing.tsx withholds transfer entry until offers exist. |
| 107 | Subscription payment bank accounts | Reviewed | Subscriptions.tsx manages primary and active accounts. Billing.tsx copies bank details. TransferHistory displays the saved bank snapshot. |
| 108 | Reversing approved subscription payments | Reviewed | Subscriptions.tsx requires a Super Admin reversal preview and reason. billing.spec.ts covers confirmation and restored access. |
| 109 | Paid subscription expiry without renewal | Reviewed | SubscriptionLifecycle.cs schedules 14, 7, 3 and 1 day reminders. PeriodSummary shows renewal and grace information. |
| 110 | Voluntary subscription cancellation | Reviewed | Billing.tsx Schedule previews Free, accepts an optional reason and allows withdrawal. BillingTests.cs checks period-end cancellation. |

## Business controls and audit

| Decision | Product rule | Status | Evidence and remaining checks |
| --- | --- | --- | --- |
| 111 | Controlled business suspension | Reviewed | BusinessControls.tsx offers a reason category, explanation and optional end date. controls.spec.ts covers suspension. |
| 112 | Access during business suspension | Reviewed | BusinessControls.tsx shows the owner a restriction notice and appeal form. controls.spec.ts exercises appeal after suspension. |
| 113 | Business reactivation | Reviewed | BusinessControls.tsx requires a reason for manual reactivation. ControlTests.cs covers scheduled restoration without session reuse. |
| 114 | Audit and activity history | Reviewed | Directory.tsx Audit and BusinessActivity.tsx expose filtered activity. controls.spec.ts includes administrator audit navigation. |

## Settings and lifecycle

| Decision | Product rule | Status | Evidence and remaining checks |
| --- | --- | --- | --- |
| 115 | Centralized platform settings and tailor-branded email | Partial | PlatformSettings validates Nigeria and NGN only. BusinessTime accepts a new time zone while several web date helpers still use Africa/Lagos. Check receipt dates and daily limits across midnight. Mailpit verifies local HTML only. |
| 116 | Initial free trial plan | Reviewed | PlanCatalog.cs sets the initial trial to Starter for 30 days. PlatformSettings.tsx separately describes complimentary Professional access. |
| 117 | Prepaid renewals and plan changes | Reviewed | Billing stores approved plan terms. ReversingCurrentPaymentPreservesPrepaidRenewalAndPreventsOverlap checks that the next period starts at the original prepaid end. |
| 118 | Permanent business deactivation and voluntary closure | Reviewed | BusinessControls.tsx separates closure from suspension with confirmation. ControlTests.cs covers Super Admin approval and address reservation. |
| 119 | Review outstanding obligations before closure | Reviewed | BusinessControls.tsx shows pending work and balances, disables premature requests and requires explicit override for blocked closure. |
| 120 | Subscription restrictions and staff permissions | Partial | PlanUsage and WorkBoard restrict employee actions. Workspaces.tsx only offers an upgrade after some owner actions fail. Show unavailable tools with Upgrade plan before submitting. |
| 121 | Controlled rollout and commercial activation | Reviewed | ControlTests passed empty launch and repeated activation. PhaseFourUpgradeTests passed a repeated upgrade with fictional Phase 3 records. Rehearse on a protected copy if production records exist at deployment. |
