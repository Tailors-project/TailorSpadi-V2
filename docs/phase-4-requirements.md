# Phase 4 requirements

Decisions 1–121 record the agreed [Phase 4](TailorSpadi_Master_Plan.md#phase-4--operate-the-businesses-and-the-platform) requirements. The [implementation plan and review](#implementation-plan-and-review) distinguish proposed details from agreed requirements.

## Module 8A — Staff management

### 1. Predefined and custom roles

Each business starts with Business Owner, Manager, Receptionist, Cutter, Tailor/Sewer and Finishing Staff. The owner can use the staff roles as provided, change their permissions and create additional roles for their business.

The Business Owner role is protected and retains full access to its own business.

### 2. Multiple roles and individual permissions

A staff member can hold multiple roles within a business. They receive the combined permissions of those roles. The owner can grant or restrict permissions for one staff member without changing the roles or affecting other staff.

An explicit individual restriction overrides all grants, including permissions granted by multiple roles. For example, if a manager is individually restricted from viewing financial reports, assigning another role that grants report access does not lift the restriction.

### 3. One business at a time for staff

A staff member can work for only one business at a time. They must leave their current business before joining another. They can hold multiple roles within that business as described in decision 2.

The existing rule that a tailor can own only one business remains in effect.

### 4. Business ownership and employment

A business owner cannot join another business as a staff member. A staff member must leave their current business before they can become a business owner.

### 5. Staff invitations

The owner assigns one or more roles and can send an invitation by email or copy a secure, single-use invitation link to share manually, for example through WhatsApp.

Eligible existing users sign in to accept. New users register and set their own password before accepting.

### 6. Verify the invited email address

The owner enters the employee’s email address for every invitation, including links shared manually. Only an eligible user with that verified email address can accept. Possessing the link alone does not grant access. No additional owner approval is required.

### 7. Invitation expiry

An unused staff invitation expires seven days after creation. The same expiry applies whether the owner sends it by email or shares the link manually.

### 8. Invitation management

Owners can view pending, accepted, expired and cancelled invitations, with the sent, expiry and acceptance times where applicable. They can copy an active link, cancel a pending invitation, edit assigned roles before acceptance and resend pending or expired invitations.

Resending an invitation or changing its assigned roles creates a new link, invalidates the previous link immediately and starts a fresh seven-day expiry period.

### 9. Delegated staff management

The owner can delegate each staff management permission separately. These permissions cover viewing staff, inviting staff, editing staff details, assigning roles, activating or deactivating staff, and removing staff.

Only the owner can create or modify roles and permissions, grant staff management privileges or set individual permission overrides. Delegated staff cannot change their own access, manage the owner or grant access beyond their authority. These limits also apply when assigning roles through invitations.

### 10. Staff deactivation and reactivation

Deactivation immediately revokes business access, invalidates active business sessions and prevents new assignments. Employment and activity history are preserved. Unfinished work stays assigned until the owner or an authorized manager reassigns it, individually or in bulk. They can view and reassign this work after deactivation.

Deactivated staff remain members of the business and cannot join another business until they leave or are formally removed. The owner or a staff member with activation permission can reactivate them without a new invitation.

### 11. Removal and former staff

Removing a staff member immediately ends their employment in the business, revokes business access and invalidates active business sessions. Their staff profile moves to **Former Staff**. Historical orders, assignments and activity records remain intact. Unfinished assignments return to the unassigned work queue.

The former employee keeps their personal account and customer memberships. They can join another business or start their own. Returning to the former business requires a new invitation.

### 12. Voluntary exit

Staff can select **Leave business**, confirm their password and acknowledge the consequences. No owner approval is required. On confirmation, the system immediately revokes business access, invalidates active business sessions, notifies the owner and records the departure as **Voluntary exit**.

The same former staff rules as in decision 11 apply. Unfinished assignments return to the unassigned queue, employment and activity history are preserved, and the employee can join another business or start their own.

### 13. Personal business membership page

Active and deactivated staff can sign in to their personal account and open **My Business Membership**. The page shows the business name and logo, assigned roles, membership status (Active or Deactivated), date joined and a **Leave business** button.

Deactivated staff can use the voluntary exit process in decision 12 without owner approval. Access to this page does not restore access to the business workspace or its records.

### 14. Rehiring a former employee

A returning employee can use the same verified email address and personal account. The business sends a new invitation with newly assigned roles. The employee signs in and accepts the invitation, subject to the membership and ownership rules in decisions 3 and 4.

Acceptance starts a new employment period with a new start date linked to the previous employment and activity history. Only newly assigned roles and permissions apply. Previous roles and individual permission overrides are not restored.

### 15. Staff profile information

Staff profiles include full name, email address, phone number, assigned roles, employment status, an automatically generated staff ID, date joined, employment type and specialization or skills. Employment types are full-time, part-time, contract and apprentice.

The profile also supports an optional photograph, an optional emergency contact and internal notes with restricted access.

### 16. Staff profile access and self-service

| Information | Business owner | Authorized manager | Employee on their own profile |
| --- | --- | --- | --- |
| Name | View | View | Edit |
| Email | View | View | Change with verification |
| Phone number and profile photo | Edit | Edit | Edit |
| Staff ID | View | View | View |
| Roles and permissions | Manage | Subject to decision 9 | View |
| Employment type | Edit | Edit | View |
| Specialization or skills | Edit | Edit | Edit |
| Emergency contact | View | Requires separate permission | Edit |
| Internal notes | Edit | Requires separate permission | Hidden |

Employees cannot edit their own employment status, roles or permissions. Voluntary exit follows decision 12. Deactivated staff retain the limited membership access described in decision 13.

### 17. Personal account and staff profile

The personal account supplies the employee’s full name and verified email. The staff profile stores the work phone number, staff photograph, emergency contact, employment information, skills or specialization and internal notes.

When accepting an invitation, the employee can choose to copy their personal phone number and photograph into the staff profile. This is a one-time copy. Later changes to the work phone number or staff photograph do not sync with the personal account or customer information, and vice versa.

### 18. Staff IDs

When an employee first accepts an invitation to a business, the system assigns a staff ID using a prefix generated from the business name and a sequential number within that business. For example, Bella Fashion issues BF-0001, BF-0002 and BF-0003.

Staff IDs cannot be edited manually or reassigned to another employee. Renaming the business leaves existing IDs unchanged. An employee returning to the same business keeps their original staff ID, with each employment period recorded separately as described in decision 14.

### 19. Permanent staff ID prefix

Once generated, the original staff ID prefix remains in use for the lifetime of the business. A rename changes neither the prefix nor the numbering sequence for future hires. For example, if Bella Fashion becomes Royal Stitches after issuing BF-0002, the next new employee receives BF-0003.

### 20. Invitation and acceptance fields

The owner or authorized manager must enter the employee’s email address, assign at least one role and select an employment type. Specialization and a personal invitation message are optional.

At acceptance, the employee’s personal account supplies their full name and verified email. The employee must provide a work phone number. A staff photograph and emergency contact are optional. The employee can use the one-time copy options in decision 17.

On acceptance, the system records the joining date and assigns a staff ID or reuses the returning employee’s original ID as described in decision 18.

### 21. Invitations from multiple businesses

An employee can receive pending invitations from multiple businesses, review each invitation and its assigned roles, decline unwanted invitations and accept one. Accepting one invitation automatically invalidates all other pending staff invitations for that employee.

The other businesses are notified that their invitations are no longer available. The notification does not disclose which business the employee joined.

### 22. Duplicate invitations within a business

Each business can have only one pending staff invitation per email address. When someone tries to invite the same person again, show only actions permitted by their staff management permissions.

| Status in this business | Response |
| --- | --- |
| Pending invitation | Offer to view, edit or resend the existing invitation. |
| Active employee | Show “Already a staff member”. |
| Deactivated employee | Offer reactivation instead of a new invitation. |
| Former employee | Allow a new invitation. |
| Expired invitation | Offer to resend it. |
| Cancelled or declined invitation | Allow a new invitation. |

### 23. Learners and apprentices

Manage learners within staff management using the Apprentice employment type and a dedicated, restricted Learner role. The one-business rule applies. Learners can access assigned work and supervised production tasks. By default, they cannot access financial or sensitive customer information.

Record the supervising tailor, training start date, expected completion date, skills, specialization and training status (Active, Completed, Suspended or Withdrawn). A learner can transition to regular employment after completing training.

### 24. Learner supervision

Each learner has one primary supervisor. The business owner can supervise learners directly or assign a qualified, authorized staff member. One supervisor can oversee multiple learners. The owner retains oversight and can change the assigned supervisor.

Supervisors can assign training tasks, monitor progress, review completed work, record acquired skills, provide feedback and recommend training completion for their assigned learners.

### 25. Training completion

The primary supervisor submits a completion recommendation and assessment. The owner can approve it, return it with feedback or extend training before approval. An owner who is also the learner’s supervisor can approve completion directly. Reaching the expected completion date does not automatically complete training.

On approval, the system marks training as Completed and records the completion date, acquired skills and final assessment. The owner can transition the learner to regular employment or end the apprenticeship and archive the learner’s record.

### 26. Required decision at training completion

When approving completion, the owner must choose one of two outcomes.

- **Retain as an employee.** The owner offers a new employment type and staff roles. Learner-specific permissions end at training completion. On acceptance, the employee keeps their staff ID, training history and assessments, and the system records the new employment start date.
- **Complete and release.** The system immediately revokes business access, archives training and employment history and returns unfinished assignments to the unassigned queue. The learner is free to join another business or start their own.

### 27. Employment offer after training

The learner receives an in-app notification and email showing the employment type, assigned roles, effective start date and options to accept or decline. The offer is valid for seven days. While it is pending, the learner can access only their personal account and the offer.

Acceptance starts regular employment with the new permissions. Declining or letting the offer expire automatically releases the learner under the release rules in decision 26.

### 28. Staff Management page

Use four tabs on the Staff Management page.

- **All Staff** lists active and deactivated staff. Learners appear in this list with a Learner badge and can be filtered separately.
- **Invitations** shows invitations and their statuses, including pending, accepted, expired and cancelled invitations.
- **Former Staff** lists employees who were removed or left voluntarily.
- **Roles & Permissions** provides role and access management.

Users can search by name, email, phone number or staff ID and filter by role, employment type and status. Show cards on mobile and tables on desktop. Show **Invite Staff** and other actions only to users with the corresponding permissions.

## Module 8B — Roles and permissions

### 29. Manager default permissions

Managers can manage styles, the catalog and customers, create and manage orders, manage quotes and discounts, assign and supervise production, and manage pickup and delivery. They can view operational reports, view payment balances and record manual payments.

By default, managers cannot reverse or correct payments, view financial reports, manage staff, change business settings or manage subscriptions. The owner can adjust these defaults subject to the owner-only controls in decision 9.

### 30. Receptionist default permissions

Receptionists can view styles and prices, register and update customers, record customer measurements, create walk-in orders, and view and track orders. They can view outstanding balances, record manual payments, print receipts and order confirmations, and confirm pickup and delivery.

By default, receptionists cannot accept or decline online orders, apply discounts, change prices, cancel orders, assign production tasks, view financial reports, manage staff or change business settings. The owner can customize these permissions subject to decision 9.

### 31. Cutter default permissions

Cutters can view only their assigned garments, including relevant measurements, style photos, instructions, fabric details and production deadlines. They can update their assigned cutting stage, add production notes and report production issues.

By default, cutters cannot view unassigned orders, customer contact details, prices or payments. They cannot edit customer measurements, assign work to others or update other production stages.

### 32. Tailor/Sewer and Finishing Staff default permissions

Both roles follow the assigned-garment access and privacy rules in decision 31. They can view relevant measurements, style photos, instructions, fabric details and deadlines, add production notes and report issues.

Tailors/Sewers can update their assigned sewing stage and handle assigned fittings under decision 34. Finishing Staff can update only their assigned finishing stage. The owner can customize permissions or assign multiple roles under decisions 1 and 2.

### 33. Quality checks and readiness for collection

Production staff complete their assigned stages. By default, business owners and managers can perform quality checks, return garments for corrections and mark garments as Ready for collection. Owners can delegate these permissions to other staff.

Authorized users can skip intermediate production stages when the prerequisites in [Phase 3 decision 28](phase-3-requirements.md) are met.

### 34. Fitting

By default, owners and managers can manage fittings across the business. Tailors/Sewers can manage fittings only for garments assigned to them. They can view fitting tasks, record observations and required adjustments, mark fittings complete and return garments for corrections.

Fitting access does not grant permission to edit a customer’s saved measurements. That requires separate permission.

### 35. Skipping production stages

Owners and managers can skip intermediate production stages by default. Other staff need explicit permission and can skip stages only within their authorized responsibilities. Mandatory prerequisites always apply.

Order history records each skipped stage, who skipped it and when. A reason is optional.

### 36. Permission changes during active sessions

Permission changes take effect immediately without requiring staff to sign in again. The backend rejects actions that are no longer authorized, and the UI refreshes available menus and actions. If a staff member attempts a newly restricted action, the UI explains that they no longer have permission.

Previous activity remains in the audit history. Deactivation and removal still revoke business sessions under decisions 10 and 11.

### 37. Preview and confirm shared role changes

Before saving a shared role change, the owner sees the permissions being added or removed and the names and count of affected employees. The preview shows how each employee’s actual access will change, including when another role or an individual override preserves or restricts access.

The owner must confirm before the changes take effect. On confirmation, the changes apply immediately and are recorded in the audit history.

### 38. Retiring and restoring roles

The Business Owner role cannot be deleted, disabled or archived. The owner can disable and restore other predefined roles and archive and restore custom roles.

Before disabling or archiving a role, the owner must resolve affected staff assignments and pending invitations. The system supports bulk reassignment to another role. Disabled and archived roles cannot be assigned. Historical activity and past role assignments are preserved.

### 39. Permissions management screen

Group permissions into expandable sections for Dashboard, Styles and catalog, Customers and measurements, Orders and quotations, Production and assignments, Payments and receipts, Pickup and delivery, Reports, Staff and learners, Business settings, and Subscriptions.

Each section provides individual checkboxes, a short explanation of each permission and controls to select or clear all permitted actions in that section. The screen handles required permission dependencies automatically and previews effective permissions before saving. The layout adapts to mobile screens.

### 40. Permission dependencies

Selecting a permission automatically selects its prerequisites and explains why they are needed. For example, selecting Edit Orders also selects View Orders. Removing a prerequisite requires confirmation before dependent permissions are removed.

The preview highlights conflicts before saving. An explicit individual restriction takes priority over automatic grants. If a required permission is restricted, the dependent action remains unavailable to that employee. The backend enforces the same rules.

## Module 8C — Work assignment and production

### 41. Flexible work assignment

The owner or an authorized manager can assign an entire order to one employee, assign individual garments to different employees or assign separate production stages within a garment to different employees. They can assign multiple garments or stages in bulk and reassign unfinished work.

Every assignment requires active business membership and the relevant permissions. Assigning work does not grant additional permissions.

### 42. Partial assignment by permission

Before confirmation, show which stages the selected employee can take and highlight any that need another employee. Assign only authorized stages. Preserve existing assignments unless the person making the assignment explicitly changes them.

Stages the selected employee cannot perform remain with their existing assignees or stay unassigned if vacant. The owner or authorized manager can assign the remaining stages separately. No additional permissions are granted.

### 43. Primary assignee and assistants

Each assigned production stage has one primary employee responsible for completion. Other authorized employees can assist. Assistants can view the assigned work, add notes and report issues. Only the primary employee or authorized management can mark the stage complete.

The activity history records each participant’s contributions.

### 44. Automatic assignment

Assigned work appears immediately in **My Tasks**, and the employee receives an in-app notification. Employees can start when ready without accepting the assignment first.

Employees can report an issue or request reassignment. Only the owner or an authorized manager can reassign work.

### 45. My Tasks dashboard

Show summary counts and filter tabs for **All Tasks**, **Overdue**, **Due Today**, **Upcoming**, **In Progress** and **Completed**. List overdue work first, followed by work due today and then upcoming work.

Each task shows the garment number, style photograph, assigned production stage, deadline, priority, primary or assistant responsibility, current status and relevant production instructions. Show only actions the employee is authorized to perform.

### 46. Optional production stage deadlines

The owner or an authorized manager can set a deadline for each production stage. A stage without its own deadline inherits the garment’s confirmed completion date. No stage deadline may fall after that date.

Stage deadlines are internal and hidden from customers. Changing a stage deadline does not change the customer’s confirmed date.

### 47. Task deadlines when a garment is rescheduled

Before confirming a new garment completion date, the owner or authorized manager sees a preview of affected tasks. For unfinished tasks, inherited deadlines follow the new date. Individual deadlines on or before the new date stay unchanged. Later individual deadlines move to the new completion date.

Completed tasks remain unchanged. On confirmation, employees whose task deadlines changed receive in-app notifications.

### 48. Production priorities

Owners and authorized managers can set **Urgent**, **High** or **Normal** priority on an order, an individual garment or a production task. Normal is the default. Priorities are internal and hidden from customers.

My Tasks automatically highlights overdue work and identifies tasks due today. Within each deadline group, list Urgent tasks first, then High, then Normal. Employees can filter by priority.

### 49. Priority inheritance

Use the first explicitly set priority in this order: task, garment, then order. If none is set, use Normal. An explicit Normal overrides a higher priority inherited from a garment or order.

Employees see the effective priority. The owner or an authorized manager can reset a priority to **Inherit** at any time.

### 50. Reporting production issues

Employees select **Report Issue** on a task and choose a category. The options are insufficient or damaged fabric, missing or incorrect measurements, unclear design instructions, equipment problems, customer clarification required and Other. Employees can describe the issue, attach an optional photograph and indicate whether work can continue.

The system notifies the owner and authorized managers. If the issue prevents further work, only the affected task becomes **Blocked**. Unaffected tasks can continue. The activity history records the issue and its resolution. Internal issues remain hidden from customers.

### 51. Resolving production issues

The employee who reported an issue can resolve it once it is fixed. The owner and authorized managers can resolve any issue in the business. Every resolution requires a note.

The task returns to its previous status only when all blocking issues have been resolved. The system records the resolution details in the activity history and sends an in-app notification to the relevant employees.

### 52. Reassignment requests

An employee selects **Request Reassignment** and provides a reason. The owner and authorized managers receive an in-app notification. The task stays with the current employee while the request is pending.

The owner or an authorized manager can approve the request by assigning another eligible employee or returning the task to the unassigned queue. Declining requires a reason. The system notifies the requesting employee of the decision and preserves previous work, notes and assignment history.

### 53. Workload visibility during assignment

When assigning or reassigning work, the owner and authorized managers see only eligible employees. For each employee, show relevant roles and specializations and counts of active, due today, overdue and blocked tasks. Highlight overdue workloads and allow sorting by workload.

Workload does not limit assignment. Management can choose any eligible employee regardless of their task counts.

### 54. Workload calculation

Each assigned production stage counts as one task. Show each employee’s primary and assistant assignments separately and add both counts to calculate their total active workload. Include blocked tasks and exclude completed, cancelled and skipped tasks.

Business-wide task totals count each task once, regardless of how many employees are assigned to it.

### 55. Production sequence and exceptions

Production stages run in sequence by default. Employees see upcoming assignments immediately, labelled **Waiting for previous stage** until the preceding work is complete. They receive an in-app notification when their task becomes available.

Owners and authorized managers can allow overlapping work or skip intermediate stages under decision 35. Mandatory production prerequisites still apply. The activity history records these exceptions.

### 56. Customer tracking during overlapping production

Customers see one production stage per garment across order tracking and notifications. When stages overlap, show the earliest unfinished active stage. Advance the displayed stage only when preceding work is completed or officially skipped. Preserve the existing Phase 3 tracking and notification behaviour.

Internal assignments, employee names, production issues and overlapping tasks remain private. Authorized management can view the full production breakdown.

### 57. Optional staff assignments

Solo tailors can continue the Phase 3 workflow and update production stages without assigning anyone. Owners can assign work to themselves if they choose. Businesses with staff can assign some or all production stages. Unassigned work remains visible to authorized management.

Introducing staff management does not change existing orders or require assignments for work already in progress.

## Module 8D — Business dashboard

### 58. Business dashboard contents

The dashboard adapts to the business settings, the signed-in user’s permissions and whether the owner works alone or with staff.

| Section | Contents |
| --- | --- |
| Order overview | Total orders, pending approvals, orders in production, ready for collection, overdue and completed orders |
| Financial overview | Total order value, payments received, outstanding balances and deposits received |
| Workshop overview | Garments by production stage, unassigned tasks, blocked tasks and staff workload |
| Upcoming activities | Today’s deadlines, upcoming fittings, scheduled deliveries and expected collections |
| Quick actions | Create a walk-in order, add a customer, add a style, record a manual payment and assign work |

Show only authorized figures and actions. When manual payment tracking is off, hide payment summaries and the payment action. Total order value remains available to authorized users under the Phase 3 reporting rules.

### 59. Dashboard date filters

Offer **Today**, **This week**, **This month** (default), **This year** and **Custom date range**. Clearly display the selected period and apply it to historical order and financial statistics. Use the same financial calculations as Phase 3 reports.

Always show current overdue orders, blocked tasks and pending approvals regardless of the selected period. Base upcoming activities on today’s date.

### 60. Dashboard links and filters

Selecting a dashboard figure opens the corresponding filtered view directly on mobile and desktop. Respect user permissions and carry over the filters that produced the figure, including the reporting period where applicable. Returning to the dashboard restores the selected period.

| Figure | Destination |
| --- | --- |
| Pending approvals | Orders awaiting approval |
| Overdue orders | Current overdue orders |
| Ready for collection | Ready garments |
| Outstanding balances | Orders with unpaid balances |
| Payments received | Payment history for the selected period |
| Blocked tasks | Workshop tasks with unresolved blocking issues |
| Staff workload | Staff workload breakdown |
| Upcoming deliveries | Scheduled deliveries |

### 61. Landing pages after sign-in

Owners and managers land on the business dashboard, receptionists on Orders and customer service, and cutters, tailors/sewers, finishing staff and learners on My Tasks. Only authorized pages and information are available.

For employees with multiple roles, use the first applicable authorized destination in this order.

1. Business dashboard
2. Orders and customer service
3. My Tasks

Employees can navigate to their other authorized pages after sign-in.

### 62. Mobile business dashboard

Show authorized sections in this order on mobile.

1. **Quick actions** — Prioritize creating an order, adding a customer and recording a manual payment.
2. **Needs attention** — Overdue orders, pending approvals and blocked tasks.
3. **Order overview** — Compact summary cards.
4. **Financial overview** — Figures permitted by the user’s access and business settings.
5. **Upcoming activities** — Fittings, collections and deliveries.
6. **Workshop overview** — Production stages and staff workload.

Use two summary cards per row where space permits, collapsible detail sections and touch-friendly controls. Avoid page-wide horizontal scrolling. Keep all authorized desktop functionality available on mobile and hide irrelevant staff sections for solo tailors.

### 63. Live dashboard updates

Update affected statistics when relevant events occur, reusing the Phase 3 live notification infrastructure where appropriate. Fall back to periodic refresh while the live connection is unavailable. Avoid unnecessary background requests when the page is inactive.

Refresh when the user returns to the dashboard. Provide a manual refresh button and display the last successful update time. Preserve selected filters and scroll position during updates.

## Module 9A — Platform administration

### 64. Predefined platform administrator roles

| Role | Responsibilities |
| --- | --- |
| Super Admin | Full platform control and administrator management |
| Operations Admin | Business management, activation and suspension |
| Support Admin | Customer and tailor support with restricted access |
| Subscription Admin | Plans, subscriptions and subscription payment records |

Only Super Admins can create platform administrator accounts and assign administrative permissions. Platform administration remains separate from business staff management.

### 65. Business privacy and temporary support access

Subject to their role, platform administrators can normally view business names and contact information, registration dates, business and subscription status, subscription plans, staff, customer and order counts, storage and usage statistics, and technical error information.

Customer measurements and photographs, individual order details, business payment records, private production notes and staff personal information are restricted by default. When a detailed investigation is necessary, the business owner can grant temporary, read-only support access. The system logs this access and automatically expires it.

### 66. Temporary support access duration

The business owner selects a duration of 30 minutes, 1 hour, 4 hours or 24 hours when granting temporary support access.

### 67. Scoped support access and accountability

The requesting administrator must give a reason. The business owner can decline the request or approve access to selected areas only. The available areas are Orders, Customers and measurements, Payments, Production, Staff and Business settings.

Access is read-only and limited to the requesting administrator and the approved areas. Administrators cannot modify, download or export business records through this access. The owner can revoke access immediately and review which records were accessed and when. Access expires automatically at the end of the selected duration without renewal.

### 68. Eligibility to request temporary business access

Only Super Admins and Support Admins can request temporary access to private business records. Super Admins handle escalations and Support Admins investigate reported problems. Both require the business owner’s approval under decisions 65–67.

Operations Admins and Subscription Admins cannot request temporary access. Managing business status or platform subscriptions does not grant access to private business records, including the tailor’s customer payment records.

### 69. Platform administrator invitations

The existing first Super Admin setup remains available for initial platform setup. After setup, only a Super Admin can invite another platform administrator. The Super Admin enters the recipient’s email address and assigns an administrative role.

Email invitations are single-use, expire after 24 hours and can be cancelled or resent. Recipients verify their email and create their own password. Administrator accounts remain separate from business and customer accounts. The system logs all administrator account creation activity.

### 70. Platform administrator sign-in

All platform administrators, including Super Admins, sign in with email and password only. No second factor is required at sign-in. Invitation acceptance still requires email verification under decision 69.

### 71. Platform administrator account management

Super Admins can deactivate, reactivate or archive other administrators. Deactivation and archiving immediately invalidate active sessions and revoke temporary business support access. Historical activity and audit records are preserved.

Administrators cannot deactivate or archive themselves. The last active Super Admin cannot be removed, deactivated or demoted. Administrative role changes take effect immediately. The system logs all administrator account management actions.

### 72. Platform administrator dashboard

| Section | Contents |
| --- | --- |
| Business overview | Total registered businesses, active, suspended and deactivated businesses, new registrations and incomplete onboarding |
| Platform usage | Total customers, staff and learners, orders, published styles and storage usage |
| Subscription overview | Active subscriptions, businesses on trial, expiring and expired subscriptions, subscription payments received and outstanding subscription payments |
| Operational overview | Pending support requests, active temporary support sessions, recent administrator activity and failed email deliveries |

Show only information authorized for the administrator’s role. Subscription payment figures concern payments to TailorSpadi. Exclude individual businesses’ private financial records.

### 73. Business directory and profiles

Platform administrators can search by business name, owner name, email address, phone number or shop address. Filters cover business status, subscription plan and status, registration date, country, state and onboarding completion.

| Profile tab | Contents |
| --- | --- |
| Overview | Business details, owner information and registration date |
| Subscription | Current plan, expiry and subscription payment history |
| Usage | Customer, staff, order and style counts, plus storage usage |
| Activity | Business status changes and administrative actions |
| Support | Support requests and temporary access history |

Profile information and actions respect administrator permissions. Actions include activation, suspension, subscription management and requesting temporary access under decisions 65–68.

### 74. In-app support requests

Business owners can open **Help & Support** and submit a subject, category, description and optional screenshots. Categories are Account and login, Orders and production, Subscription and billing, Technical issues, Feature suggestions and Other.

Each request has a reference number and a status of Open, In Progress, Awaiting Response, Resolved or Closed. Owners and support administrators can exchange messages, receive notifications and review the conversation history.

Submitting a support request does not grant access to private business records. Temporary access still requires separate owner approval under decisions 65–68.

### 75. Public support form

Users who cannot sign in can submit a public support form with their full name, email address, issue category and description. They can include a business name or shop address where applicable.

Require email verification before processing the request. Generate a support reference number and allow correspondence by email. Apply spam prevention and submission limits. Responses must not reveal whether an account exists.

## Module 9B — Subscription plans and management

### 76. Subscription model

TailorSpadi supports four options.

- **Free plan** provides ongoing access with limited features and usage.
- **Free trial** provides temporary access to premium features.
- **Paid plans** offer higher usage limits and additional features.
- **Custom plans** support special arrangements for larger fashion businesses.

Authorized platform administrators can configure plan names, prices, features, usage limits and trial durations without code changes.

### 77. Owner-initiated free trial

Every new business starts on the free plan. Each business can use one free trial. The owner can select **Start Free Trial** when ready and review the premium features and trial duration before activation. No payment details are required.

When the trial expires, the business returns to the free plan unless it has upgraded. Existing business records are preserved.

### 78. Default trial duration

The free trial lasts 30 days by default. Authorized platform administrators can configure the duration under decision 76.

### 79. Trial extensions and expiry reminders

Changes to the default trial duration apply only to future trials. Super Admins and Subscription Admins can extend individual trials. Each extension requires a reason and is recorded in the audit history.

The dashboard shows the remaining trial days. Owners receive email and in-app reminders 7 days, 3 days and 1 day before expiry, followed by confirmation when the trial expires. Unless upgraded, the business automatically returns to the free plan under decision 77.

### 80. Trial features and usage limits

Authorized platform administrators designate an existing paid plan for free trials. Trial businesses receive that plan’s features, staff and learner limits, style and order limits, storage allowance and reporting capabilities.

Changing the designated plan applies only to future trials. Businesses already on trial keep their original trial plan.

### 81. Initial subscription plans

| Plan | Intended audience |
| --- | --- |
| Free | Beginners and occasional tailors |
| Starter | Established solo tailors |
| Professional | Growing businesses with staff and learners |
| Enterprise | Large fashion houses requiring custom arrangements |

Authorized platform administrators can create additional plans and configure plan names, prices, features and limits without code changes.

### 82. Subscription billing periods

Paid plans support monthly (1 month), quarterly (3 months), semi-annual (6 months) and annual (12 months) billing. Authorized platform administrators can enable or disable each period per plan and set independent prices, including discounts for longer subscriptions.

Administrators can configure custom subscription durations for Enterprise customers.

### 83. Manual subscription payment verification

The business owner selects a plan and billing period. TailorSpadi displays its configured bank account details. The owner transfers funds outside the platform, then submits a payment reference and optional proof of payment.

A Super Admin or Subscription Admin manually verifies the payment. Approval activates or renews the subscription. Rejection requires a reason. The owner receives a notification of the decision and can view subscription payment history.

Subscription payments are separate from the customer payments tracked by each tailor. Neither workflow processes money through a payment gateway.

### 84. Access during subscription payment verification

Show **Payment verification pending** on the dashboard. Free businesses stay on the free plan. Trial businesses keep trial benefits until the trial expires, then follow decision 77. Paid businesses keep their existing benefits until expiry. New or upgraded features become available only after payment approval.

If a paid subscription expires while renewal verification is pending, extend the existing benefits for a three-day grace period from expiry. This grace period applies only to pending paid renewals. Preserve existing business records throughout.

### 85. Subscription start and renewal dates

| Scenario | Start of the new paid period |
| --- | --- |
| First paid subscription | Payment approval date |
| Early renewal | Immediately after the current paid period ends |
| Renewal approved during the three-day grace period | Original expiry boundary, including the grace days in the renewed period |
| Renewal approved after the grace period | Payment approval date |

Early renewal preserves all unused subscription time. Calculate billing periods in calendar months. If the target month lacks the intended day, use its last valid day. Owners can see their current and upcoming subscription periods.

### 86. Mid-subscription upgrades

The business owner can choose an immediate prorated upgrade or schedule an upgrade for the next renewal.

- **Immediate upgrade.** Calculate the difference between the current and new plan prices for the remaining portion of the billing period. The owner pays that difference manually. The upgrade takes effect after payment approval and keeps the existing expiry date.
- **Upgrade at renewal.** Keep the current plan through the paid period. Apply the new plan at renewal subject to payment approval.

Renewals on the upgraded plan use the new plan’s price.

### 87. Scheduled downgrades

The owner can schedule a downgrade to a lower paid plan or the free plan. Show a preview of the features and limits that will change. The owner can cancel the scheduled downgrade before it takes effect.

Keep the current benefits until the paid period expires. At expiry, apply the lower plan’s restrictions and preserve all existing business records. No refund is issued for the current paid period.

### 88. Usage above plan limits after downgrade or trial expiry

Keep existing styles published and existing employees active, subject to the features available on the new plan. Customers, orders and measurements remain accessible, and the business can complete existing orders. Never automatically delete business data to enforce a limit.

Block new additions only in categories where usage has reached or exceeded the new limit. Show current usage against each limit on the dashboard so the owner can reduce usage or upgrade.

### 89. Configurable plan limits

| Resource | Usage measure |
| --- | --- |
| Published styles | Total active |
| Staff members | Total active |
| Learners | Total active |
| Customer records | Total stored |
| Orders | Monthly |
| Custom design requests | Monthly |
| Photos per style | Per style |
| Storage space | Total usage |

Authorized platform administrators can set a numerical limit, allow unlimited usage or set a zero allowance where applicable for each resource. Business owners can see usage, remaining allowances and upgrade options.

### 90. Monthly order allowance

Count each order once in the month it is accepted, regardless of garment quantity. Confirmed walk-in orders and accepted custom design quotes count. Pending orders, declined orders and orders cancelled before acceptance do not count. Cancellation after acceptance does not restore the allowance. Production and completion do not consume additional allowance.

Usage resets on the first day of each calendar month in the business’s time zone. At the limit, block new order acceptance until the monthly allowance resets or a plan upgrade provides more capacity, except for existing quotations under decision 93. Existing accepted orders can always be completed.

### 91. Customer checkout at the monthly order limit

Customers can still browse styles, add items to the cart, submit orders and cancel pending orders. New orders remain pending approval. Notify the owner that the limit has been reached and that they can upgrade or wait for the monthly reset. Keep the subscription restriction private to the business.

Existing accepted orders continue normally. The acceptance limit in decision 90 still applies.

### 92. Monthly custom design request allowance

Count a custom design request once, when the tailor sends the first quotation. Submission and requests declined before quotation do not count. Revisions and extensions consume no additional allowance. Customer rejection does not restore the allowance.

At the limit, block first quotations for additional requests until the monthly reset or a plan upgrade provides more capacity. An accepted quotation also counts toward the separate monthly order allowance under decision 90.

### 93. Existing quotations at the monthly order limit

Customers can accept valid quotations issued before the business reached its monthly order limit. Create the accepted order normally and count it once, even if usage exceeds the limit. Notify the owner of the overage without exposing subscription restrictions to the customer.

While the monthly order allowance is exhausted, the business cannot issue new quotations, even if its custom design allowance has capacity.

### 94. Separate staff and learner allowances

A single tailor can operate the business as its only user, even when the plan allows zero staff and zero learners. The owner uses neither allowance and can carry out production without creating a separate employee account or assigning tasks, as described in decision 57.

Count each active regular employee once toward the staff limit, regardless of how many roles they hold. Count active learners only toward the separate learner limit. Deactivated and former employees and suspended, completed or withdrawn learners do not count.

Pending invitations do not reserve capacity. Check the relevant allowance at acceptance and reactivation. A learner moving into regular employment requires an available staff slot.

### 95. Initial staff and learner allowances by plan

| Plan | Additional active staff | Active learners |
| --- | ---: | ---: |
| Free | 0 | 0 |
| Starter | 2 | 2 |
| Professional | 10 | 10 |
| Enterprise | Custom | Custom |

These are configurable defaults. The owner is excluded from both allowances, so the Free plan supports one tailor working alone.

### 96. Initial monthly order and quotation allowances

| Plan | Accepted orders per month | First quotations per month |
| --- | ---: | ---: |
| Free | 20 | 5 |
| Starter | 100 | 50 |
| Professional | 500 | 200 |
| Enterprise | Custom | Custom |

Authorized platform administrators can change these defaults in the administrator dashboard without code changes or redeployment. Decisions 90–93 govern usage counting and exceptions.

### 97. When plan changes take effect

New subscribers receive updated plan settings immediately. Existing paid subscribers keep their purchased features, limits and pricing until their next unpaid renewal under decision 117. Authorized platform administrators can choose to apply beneficial limit increases immediately.

Changes to the free plan apply immediately to existing free businesses, with existing records protected under decision 88. Notify subscribers of upcoming changes and record every plan change in the audit history.

### 98. Initial published style and photo allowances

| Plan | Published styles | Photos per style |
| --- | ---: | ---: |
| Free | 10 | 3 |
| Starter | 50 | 5 |
| Professional | 200 | 8 |
| Enterprise | Custom | Custom |

Authorized platform administrators can change these defaults. Only published styles count toward the published style limit. Unpublishing a style releases its slot.

### 99. Initial storage allowances per business

| Plan | Storage |
| --- | ---: |
| Free | 100 MB |
| Starter | 500 MB |
| Professional | 2 GB |
| Enterprise | Custom |

Authorized platform administrators can configure these limits. Storage usage includes published and draft style photographs, custom design reference images, fabric and production photographs, staff profile photographs and business branding images.

### 100. Storage optimization and enforcement

Automatically compress uploaded images while preserving visual quality. Measure storage usage after compression and reject uploads that would exceed the business’s allowance.

Show used and remaining storage, notify owners at 80%, 95% and 100% usage, and offer an upgrade when storage is exhausted. Owners can remove unused files to recover space. Protect files linked to historical orders and business records. Never delete existing files automatically.

### 101. Unlimited customer records by default

All plans, including Free, allow unlimited online and walk-in customer records by default. The number of existing customers does not block new registrations or walk-in customer creation. Monthly order allowances still apply independently.

Authorized platform administrators can configure customer record limits later under decisions 89 and 97.

### 102. Default features by subscription plan

Feature availability and usage limits both apply. Authorized platform administrators can configure features for each plan. Enterprise features are customizable.

| Features | Free | Starter | Professional |
| --- | --- | --- | --- |
| Business website, style catalog, customer management and measurements | Yes | Yes | Yes |
| Order management, manual payment tracking, custom design quotations and production tracking | Yes | Yes | Yes |
| Basic dashboard | Yes | Yes | Yes |
| Staff, learners and work assignments | No | Yes | Yes |
| Advanced reporting and PDF and Excel report exports | No | Yes | Yes |
| Custom staff roles and advanced permission overrides | No | No | Yes |

### 103. Premium features after a downgrade

Existing custom roles and individual permission restrictions remain effective within the features available on the new plan. Owners cannot create additional custom roles or grant new premium permissions outside the plan. They can still revoke access, deactivate staff and reduce permissions. A downgrade must never expand anyone’s access.

Preserve existing reports and business records. Premium reports and exports become unavailable if the new plan excludes them. Upgrading to an eligible plan restores the corresponding premium functionality.

### 104. Staff and learner access on return to Free

When a business returns to Free, immediately suspend staff and learner access to the business and invalidate their active business sessions. This suspension does not end employment. Preserve employment records, roles, permissions and training history. Staff and learners can still use their personal accounts and leave voluntarily.

The owner can continue managing existing orders independently and remove employees, but cannot invite new staff or learners. After upgrading, the owner can reactivate eligible employees and learners within the new plan’s limits. Access is not restored automatically.

### 105. Existing businesses at subscription launch

Businesses registered before Phase 4 deployment receive 30 days of complimentary Professional access starting at commercial activation under decision 121. Preserve their existing records and operations. Notify owners by email and in-app, and require no payment details.

After 30 days, businesses return to Free unless upgraded. The complimentary period does not consume the owner-initiated free trial in decision 77.

### 106. Subscription pricing before launch

Create the predefined paid plans without fixed prices. Authorized administrators configure each billing period’s price in the administrator dashboard. Nigerian naira (₦) is the default currency, and the Free plan remains ₦0. Do not hard-code paid prices.

Keep paid subscriptions unavailable for purchase until the applicable price and TailorSpadi’s payment details are configured.

### 107. Subscription payment bank accounts

Super Admins can add, edit, activate and deactivate multiple TailorSpadi bank accounts. Each account has a bank name, account name and account number. Designate one account as primary and audit every bank account change.

Business owners can select an active account and copy its details. Each payment submission records the selected account and retains the bank details as they appeared at submission, even if the account is later changed or deactivated.

### 108. Reversing approved subscription payments

Only Super Admins can reverse an approved subscription payment. They must provide a reason and preview the impact on subscription access before confirming. Keep the original payment unchanged, create a linked reversal record and audit the reversal.

Restore the business’s previous valid subscription entitlement and notify the owner by email and in-app. A reversal corrects platform records only. Any refund is handled manually outside TailorSpadi.

### 109. Paid subscription expiry without renewal

Send the owner email and in-app reminders 14, 7, 3 and 1 day before expiry. Display a renewal reminder on the business dashboard.

When a paid subscription expires without renewal, automatically return the business to Free, preserve all business records and apply the Free plan restrictions. Only businesses awaiting renewal payment verification receive the three-day grace period in decision 84. Owners can resubscribe at any time.

### 110. Voluntary subscription cancellation

The owner selects **Cancel subscription** and reviews the features and limits that will change. A cancellation reason is optional. Paid benefits continue until the end of the paid period, and the owner can withdraw the cancellation before expiry.

At the end of the paid period, the business automatically returns to Free. No refund is issued automatically. Preserve the cancellation history.

## Module 9C — Business suspension and reactivation

### 111. Controlled business suspension

Super Admins and Operations Admins can suspend a business. They must select a reason category and provide an explanation. Categories include fraudulent activity, policy violations, security concerns and platform misuse. A suspension can be indefinite or temporary with a scheduled end date.

Notify the business owner by email and in-app, record all suspension actions in the audit history and preserve business records. Subscription expiry alone does not trigger suspension.

### 112. Access during business suspension

Immediately invalidate active business sessions and revoke staff and learner access to the business. Show a temporary unavailability message on the public storefront without disclosing the suspension reason. Block new orders and preserve existing orders and business records.

The owner retains limited access to suspension details and support, including the ability to submit an appeal. Customers retain access to their personal accounts outside the suspended shop.

### 113. Business reactivation

Temporary suspensions end automatically on the scheduled date. Super Admins and Operations Admins can lift a temporary suspension early or end an indefinite suspension. Manual reactivation requires a reason.

Subscription time continues during suspension. On reactivation, restore access to preserved business records according to current permissions, membership status and subscription restrictions. Anyone whose session was invalidated must sign in again. Notify the owner by email and in-app and audit every reactivation.

### 114. Audit and activity history

Record significant staff invitations, removals and permission changes, production assignments and status changes, manual payments and reversals, subscription and plan changes, business suspensions and reactivations, administrator account management, temporary support access and sensitive business settings changes.

Each entry identifies the actor, date and time, action and affected business or record. Include previous and updated values where appropriate and a reason when required. Never record passwords, authentication tokens or other secrets.

Business owners can search and filter their own business activity. Platform administrators can search and filter audit records within their permissions, subject to the privacy restrictions in decisions 65–68. Audit records cannot be edited or deleted through the application.

## Platform settings and business branding

### 115. Centralized platform settings and tailor-branded email

Super Admins manage platform settings through the administrator dashboard. Existing delegated administrator permissions still apply.

| Area | Settings |
| --- | --- |
| Platform identity | Name, logo, favicon and contact details |
| Regional defaults | Currency, country and time zone |
| Registration | Enable or disable new business registrations |
| Subscriptions | Plans, prices, features, limits and trial settings |
| Payments | Bank accounts and payment instructions |
| Notifications | Reminder preferences |
| Support | Support email, phone number and categories |
| Storage | Upload limits, allowed file types and image compression |
| Maintenance | Maintenance mode and public announcements |
| Legal | Terms and conditions and privacy policy |

Audit settings changes and require confirmation for sensitive changes. Keep infrastructure credentials and secrets outside the dashboard. Apply updates without redeployment wherever technically appropriate.

Business emails automatically use the sending shop’s existing name, logo, colours and contact details. Maintain shared email templates in the backend. Neither the tailor backoffice nor the platform administrator dashboard provides template management. Changes to one shop’s branding affect only that shop’s emails.

All business and platform emails must use well-structured HTML that adapts to mobile and desktop screens. Use a consistent reading order.

1. A branded header identifies the shop or TailorSpadi.
2. A clear heading and short summary explain what happened.
3. Labelled details show the relevant information, such as an order number, status or date.
4. When action is needed, a clearly labelled button or link explains the next step.
5. A footer provides relevant contact information and notification preferences where applicable.

Use readable text, sufficient colour contrast and descriptive alternative text for meaningful images. Keep essential information and actions usable when images are blocked. Include a plain-text alternative with the same key details and links.

## Subscription and business lifecycle clarifications

### 116. Initial free trial plan

Starter is the initial plan for the 30-day owner-initiated free trial. Authorized administrators can change the designated plan for future trials under decision 80. Existing businesses still receive the separate 30-day Professional launch offer under decision 105 without using their trial.

### 117. Prepaid renewals and plan changes

An approved prepaid renewal keeps the price, features and usage limits purchased for the entire prepaid period, even if the plan changes before that period begins. Never require a top-up for an already approved period because of a plan change. Apply revised terms at the next unpaid renewal. Authorized administrators may apply beneficial increases immediately.

### 118. Permanent business deactivation and voluntary closure

Permanent deactivation is separate from suspension. Owners can request voluntary closure through business settings. Only a Super Admin can approve a request or directly deactivate a business. Deactivation requires a reason and explicit confirmation.

On deactivation, take the storefront offline, revoke all business access and invalidate all business sessions. Release staff and learners from their memberships. Preserve business records and historical transactions, reserve the original shop address and allow the former owner to establish another business. Audit all closure requests, decisions and deactivation actions.

### 119. Review outstanding obligations before closure

Before voluntary closure, show the owner pending orders, unfinished garments and outstanding balances. Require the owner to complete or cancel unfinished orders and acknowledge the consequences of closure. Outstanding manually tracked balances may remain if the owner explicitly acknowledges them.

Preserve payment history. Closure never initiates refunds or other financial transactions. In exceptional circumstances, a Super Admin can override closure restrictions only with a mandatory reason and an audit record.

### 120. Subscription restrictions and staff permissions

Owners see unavailable premium features with an **Upgrade plan** option. Hide excluded features from employees. Employees can see subscription pricing and billing details only if explicitly authorized.

Subscription restrictions take precedence over granted permissions. Enforce them in the backend and preserve existing permission settings. Upgrading restores eligible features without reconfiguring permissions. Staff and learners suspended under decision 104 still require owner reactivation.

### 121. Controlled rollout and commercial activation

Deploying Phase 4 does not start the complimentary period. Preserve existing accounts, ownership, shop addresses, branding, settings, customers, measurements, orders and payment records. Recognize existing owners automatically and let existing businesses continue operating without new subscription restrictions until commercial activation.

A Super Admin configures and verifies plans, pricing and payment details before activating subscriptions. At activation, start the 30-day Professional period for businesses eligible under decision 105 and notify their owners. Repeating migration or activation must not duplicate grants or restart the clock. Activation must succeed with no eligible businesses. New businesses follow decision 77.

There is no production data at the time of planning. Verify a clean installation on an empty database and rehearse upgrades on a disposable database populated with fictional Phase 3 records. Keep test data out of production. If production records exist by deployment, also rehearse the upgrade on a protected backup copy.

## Implementation plan and review

The following workflow and delivery sequence are proposals for review before coding.

### Proposed email delivery

Resolve the shop from the message and apply its branding to order updates, quotations and collection notices. Use default colours and omit missing logos or optional contact details. Render responsive HTML with a plain-text alternative and preserve the configured sender address. Use TailorSpadi branding for platform account recovery, verification, subscription billing and administration. Respect Phase 3 email preferences and keep manual customer payments free of automatic payment alerts.

### Review findings

| Decisions | Interaction or open point | Proposed handling |
| --- | --- | --- |
| 32–34 | A Tailor/Sewer also needs assigned fitting access. | Test fitting separately from permission to change saved measurements. |
| 88, 103–104 | Exceeding a staff count differs from losing the staff feature entirely. | Preserve existing staff access on an over-limit staff plan. Suspend it on Free. |
| 90–93 | Quotes issued before the order cap are an exception to the acceptance block. | Count the accepted quote once, notify the owner and block new quotes. |
| 80–81, 105, 116 | The initial trial uses Starter. The launch grant uses Professional. | Verify that the launch grant leaves the one-time trial available. |
| 85–87, 97, 117 | Approved prepaid periods retain their purchased terms. | Change a plan after early renewal and verify that revised terms first apply at the next unpaid renewal. |
| 111–113, 118 | Suspension preserves memberships while permanent deactivation releases them. | Verify both outcomes, including owner-requested closure and Super Admin approval. |

### Proposed delivery and acceptance sequence

| Work | Acceptance check |
| --- | --- |
| Access controls and audit history, then staff invitations and membership (8A–8B) | Test two shops, invitation races, individual restrictions, immediate revocation and voluntary exit. |
| Workshop and business dashboard (8C–8D) | Run solo and staffed orders on mobile and desktop. Verify stage access, one count per task and totals against Phase 3 reports. |
| Platform administration and support (9A) | Test administrator separation, approved support scope, expiry and revocation across active sessions. |
| Subscriptions and business access (9B–9C) | Test empty installation, upgrade with fictional businesses and repeated activation under decision 121. Verify plan changes, manual payment approval and reversal, expiry, suspension and restored access. |
| Platform settings and automatic email branding (115) | Inspect platform messages and emails from two differently branded shops in Mailpit. Check HTML reading order, mobile and desktop layouts, contrast, blocked images, working links, equivalent plain text, opt-outs and cross-shop isolation. |
| Final acceptance | Run regression checks for Phases 1–3 and independent backend and UI reviews. Record evidence separately from this requirements document. |

## Stage 13 clarifications

These decisions supersede conflicting wording in decisions 1–121. The original numbers remain stable for QA.

### Identity and photographs

- C1. Update names across linked accounts and current employment. Audit both names, notify each affected business owner and preserve issued documents.
- C2. Require the current password and an OTP at the new address. Keep the old address active until verified, reject duplicates, then notify the previous address and affected owners, audit and sign out every session. Preserve staff IDs, permissions and employment history.
- C3. Customers, tailors, employees and learners may upload, replace or remove their own optional private photo. Employers cannot edit it.
- C4. When joining, employees and learners can preview and copy an existing personal photo once, upload a separate photo or skip. Hide copy when unavailable. Allow later staff photo edits without syncing.
- C5. Exclude personal and staff photos from storage quotas. Keep one compressed image per user and one per employment, release replaced or removed images and retain former staff photos.
- C6. Apply Super Admin upload settings (default 2 MB, JPEG, PNG and WebP). Preserve proportions within 512 × 512, strip metadata and show a preview and clear validation errors.

### Storage and regional settings

- C7. Count actual compressed bytes once on upload, replacement and deletion. Reconcile daily and on Super Admin request. Audit corrections and never delete files to enforce quotas.
- C8. Preserve missing or inaccessible file records and last known sizes. Retry transient failures, flag unresolved cases, alert Super Admin once, audit detection and resolution and allow manual retry. Show safe placeholders without storage details.
- C9. Use one platform time zone, initially Africa/Lagos, across dashboards, reports, receipts, notifications, subscriptions and deadlines. Confirm and audit Super Admin changes. Store instants in UTC and preserve history.
- C10. Keep Nigeria and NGN read-only. Share money formatting (₦15,000.00), preserve historical currencies and keep payment tracking manual.

### Premium access and usage

- C11. Show owners locked features with a mobile-friendly explanation, benefit, minimum plan, applicable price, Upgrade plan and Maybe later. Hide excluded features from employees and learners. Preserve historical access after downgrade.
- C12. Highlight the minimum qualifying plan in Subscription, show current plan and actual upgrade cost, compare higher qualifying plans, offer an eligible free trial and allow return to the original screen. Require manual transfer approval for paid access.
- C13. Show usage and notify owners in-app at 80%, 90% and 100% with an upgrade action. Email only at 100%. Avoid duplicates and preserve records and access to existing data.
- C14. Reset orders and quotes on day one of the local month. Rearm storage, staff, learners and published styles only below 75%. Recalculate on upgrade. Send only the highest threshold crossed together and skip unlimited resources.
- C15. For missing prices show benefits, “Pricing currently unavailable”, priced alternatives, eligible qualifying trials and Contact Support with the feature and plan prefilled. Require valid pricing and payment details for submissions. Never label an unpriced paid plan free.
