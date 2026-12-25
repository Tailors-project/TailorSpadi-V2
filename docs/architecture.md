# Architecture and implementation decisions

TailorSpadi is a layered modular monolith: one API, one PostgreSQL database and
three React applications. Domain has no framework dependencies. Application holds
feature commands/queries, validators and the persistence contract. Infrastructure
implements EF mappings, hashing, tokens, storage and tenant resolution. API endpoints
remain thin. There is no generic repository, custom mediator or transaction pipeline.

## Identity and authorization

Users are global; normalized email is unique. TenantMembership joins a user and a
business with an active flag and a static role. TenantOwner can ManageBusiness;
customer memberships cannot access the business workspace. PlatformAdmin is a
separate account scope, audience and login. Provisioning is opt-in with no defaults.
Account and membership status commands authorize their callers. Tenant status changes
require an administrator and invalidate cached resolution after commit. Management
endpoints/UI are deferred because Module 2 admin is a protected placeholder.

Access JWTs last 15 minutes and live in memory. Refresh tokens contain 256 random
bits; only hashes, scope, security stamp, family and replacement metadata persist.
Rotation uses optimistic concurrency. Reuse, including concurrent replay, revokes
the family. Password reset/change and account deactivation invalidate old security
stamps. Password change preserves only the current refresh family, with its new stamp.
Tenant/user/membership status is checked before session use. Tenant deactivation
revokes its refresh tokens. Revoked refresh sessions cannot return after reactivation.

Cookies are host-only, HttpOnly, Secure and SameSite=Strict. Platform, tenant and
administrator scopes use separate names. Refresh/logout require the custom
X-Requested-With header and exact accepted Origin. Host handoff requires a fresh
login on the destination tenant; no tokens are passed in URLs or persistent browser
storage. Reset tokens are removed from the browser address bar when read. Normal
structured logs omit tokens and email bodies. For local testing, Development can
print full email previews to the console/debugger with `Email:ShowInConsole=true`.
Production never registers that adapter; SMTP delivery uses the configured host and sender with STARTTLS.

## Tenancy and persistence

Only the accepted hostname determines the tenant. Nginx passes Host and replaces
forwarded protocol/address; the API trusts only configured proxy addresses and
ignores X-Forwarded-Host. Gateway/API domain configuration is aligned through
TENANCY_BASE_DOMAIN. Host validation does not establish tenant existence: database
resolution returns 404 for unknown/incomplete and 403 for suspended/deactivated.
Positive and negative cache entries have bounded size/lifetime and explicit invalidation.

Membership reads use a query filter. Handlers also authorize/predicate requests;
SaveChanges guards reject cross-tenant writes. Global onboarding accesses a draft
only through the authenticated owner's link. Tenant refresh records have a composite
foreign key to membership, and a check constraint binds scope to tenant presence.
Audit records reference valid users/tenants. Assigned subdomains cannot be changed
through EF writes. Direct database administration remains a privileged boundary.

A tailor can create one business and resume its unfinished draft. Business details,
branding and the selected slug/review step persist. Completion performs one atomic
SaveChanges for tenant activation, owner membership and audit. Unique constraints
and bounded retries resolve concurrent suffix allocation and double submission.
Slug normalization retains the meaning of '&' as 'and'; server allocation appends a
three-digit suffix, rejects reserved names and reports exhaustion.

Schema changes are deployment steps. Startup never calls Migrate or EnsureCreated.
The committed initial migration and relationship migration are tested against empty
PostgreSQL databases and compared with the current model.

## Files and frontend

Logos are decoded within byte/pixel limits, re-encoded to PNG and stored with random
keys outside publicly served files. Only the owning draft user or active business
owner can upload. Failed database changes remove new files; replacement removes old
files, with bounded filesystem retries. Persistent storage errors are visible rather
than silently swallowed. Use backups and disk monitoring for deployed storage.

The shared frontend package exists to avoid duplicating session restoration,
refresh queuing, HTTP error mapping, guards and forms across the three apps.
React Hook Form manages fields; TanStack Query manages server state. Date/time
helpers retain Africa/Lagos presentation; backend instants use TimeProvider and UTC.

## Deployment limits

Compose is a local HTTPS setup. Production additionally needs real DNS/certificates,
secret management, storage/backups, monitoring, a real email adapter and reviewed
proxy/host configuration. Production tracking, payments, staff invitations and
management dashboards are later modules.

## Order submission and review

The storefront uses `/api/customer/orders` for the current user's orders. The
owner workspace uses `/api/backoffice/orders` for shop-wide reads, walk-in
creation and acceptance or decline. Both use the tenant filter, existing
Commerce permissions and private, non-cacheable responses.

Checkout compares the saved cart revision and a token computed from eligible
items, including the measurements the customer reviewed. The server recalculates
prices and quantities. A single SaveChanges transaction inserts the order and
removes purchased lines. The tenant, actor and request ID identify a retry.
The database enforces uniqueness even if two requests overlap.

Each order preserves a contact snapshot and immutable garment details grouped
by cart line. The API assigns one garment number per physical unit using the
order number and its stable position. Decisions store one completion date per
garment or a customer-visible decline reason. Submission and review record their
own actor and timestamp. A status concurrency check prevents competing decisions.
For later modifications, retain existing numbers and append new garments without
reordering or deleting the original positions.

## Catalog, customers and shopping

A style belongs to one tenant. Saving a draft updates its private snapshot.
Publishing updates the public snapshot and searchable fields together. A version
check prevents a stale editor from overwriting a newer save or discard. Public
photo reads require the image to belong to the published snapshot. Management
endpoints require the business permission and the current tenant.

Signed-in customers own their address book and reusable measurement profiles.
Walk-in records belong to the shop. A cart line references its chosen profile,
and the review response includes only the fields required by the garment.
Customers can review selections before submitting an order. A deferred cart line
keeps the profile reference for the wearer's name but shares no measurement values.

### Wearers and fabric

Customer profiles remain private to the signed-in user. Extra walk-in profiles
live with their shop-owned contact. Measurements retain previous values and
units when edited. An undated legacy record prompts review instead of assuming
a recent confirmation. Shop settings start with editable templates and inches.
The first settings save persists the review decision, including an empty list
when all templates have been removed.

The immutable submission stays separate from current preparation data indexed
by garment position. Each preparation write checks the accepted status and
order revision. The original receipt actor and UTC time survive subsequent
edits. Customer responses exclude the actor and private fabric details. The
gateway permits up to 5 MiB on the garment route for three base64 photos,
each limited to 1 MB before re-encoding as a small WebP. Photos are stored
with the preparation record. Review storage and response size for large batch
orders before expanding photo limits.

Guest carts use an opaque host-only cookie and a server-side record. On sign-in,
the API merges a guest cart into the signed-in customer's cart for the same shop.
The merge is retry-safe. Current public prices and availability determine which
lines contribute to the total. A changed price requires explicit acceptance.

### Custom designs and order changes

Design requests are scoped to one tenant and one customer. Only the customer
and that shop's managers can read the reference photos. Up to three images
are re-encoded server-side per request or walk-in order. The current quote
and all earlier versions stay on the request. Each response checks the
expected revision, UTC expiration and existing decision. An accepted order
and its link to the design commit together. The unique order request key
prevents duplicate acceptance.

Order changes retain actor, time, scope, decision and applicable amount or
date. Hold and cancellation sets use stable garment positions. Holds block
preparation for the affected garments only. An approved cancellation preserves
the submitted rows, reduces the active subtotal and prorates any discount from
its initial basis. Extra charges are separate from the discount calculation.
A repeat uses approved instructions and validates current catalog terms before
adding a fresh draft. A manager copy is a private walk-in draft and requires
customer selection or confirmation. Neither route copies financial history,
dates or measurements.

### Workshop

The workshop uses stable garment positions and the order revision. Stage
changes check each target separately and commit successful changes together
with any fabric receipts. An older revision cannot overwrite another update.
An entry in the production map locks measurements even after a return to
the initial stage. The shop can review earlier measurements after a correction.

The workshop queue streams tenant orders and retains one page of summaries.
Search and reminder counts scan matching order snapshots, including their
embedded images. A dedicated indexed projection would reduce read costs for
large shops. Fulfilled garments remain in the archive while their active
alterations appear separately in the queue. Each alteration has a server-issued
identifier, a separate amount and its own approval state.

### Order documents

Accepted orders store separate confirmation, production sheet and label revisions
in the existing order change record. Each mutation compares the projected fields
and saves changed revisions alongside the order. Existing accepted orders start
with their current details. Earlier document copies cannot be reconstructed.
New catalog orders retain a copy of the style cover at submission. Immutable
design photos and revision-specific fabric images are referenced by index in
the response to avoid duplicating image bytes for repeated garments.

Customers can read only their own confirmations. The shop management policy
protects sheets, labels and Workshop search. Labels and sheets share a
stable garment number. Staff with management access can search for it in
active work or the archive. Shop branding and display units use
the current shop settings on reprint.

The print preview and local PDF generator share the same document fields.
The browser loads the PDF library and embedded fonts on demand. WhatsApp
opens a draft only after a user chooses to share. Walk-in drafts omit the
account link.

### Manual payment records

The ManualPayments migration adds optional order ledger JSON and shop tracking
preferences. A missing ledger represents no receipts. Existing billable
alterations use their agreed charges. Each receipt records its actor, order,
optional alteration ID and UTC timestamp. A correction appends a reversal and
replacement linked to the same original. The correction has its own audit
timestamp and retains the receipt date for local daily and monthly totals.

The order revision guards concurrent balance changes. Tenant concurrency
checks protect handover, payment writes and acceptance against settings
changes. Receipt retries compare the submitted details before returning
success. Order and alteration balances are independent. Reducing an order
total caps the requested deposit and leaves any overage for external settlement.

Customers can read their own balances and history. Notes, correction reasons
and staff identifiers are restricted to managers. Disabling tracking suppresses
the payment view, dashboard totals and payment-specific confirmation versions
without deleting the underlying entries. Production sheets and labels never
include payment amounts.

### Pickup and delivery

The shop settings determine which methods a new order can use. The order
keeps its own address, method choices, dispatch attempts and handover history.
An approved fee contributes to the balance separately from garment discounts.
An outstanding balance requires acknowledgement at release. Garments with a
courier stay unavailable for a second release or cancellation approval until
the shop confirms their return. Delivery completes the selected garments only.

### Order communications

The order transaction writes a notification for each authorised recipient.
The unique event key prevents duplicate rows on retries. A composite foreign
key binds each recipient to their membership of that shop. A background
worker selects committed rows with PostgreSQL row locks and sends an inbox
invalidation to the authenticated SignalR group. Clients fetch their own
inbox over HTTPS. Long polling keeps bearer tokens in the authorization
header. The current setup targets one API replica and periodically refreshes
the inbox if live updates are interrupted.

SMTP is optional. When configured, the worker rechecks membership and email
preferences before sending. Failures retry with increasing delays. A crash
after SMTP acceptance but before the database commit can repeat an email.
Unconfigured instances keep the inbox and skip email delivery. Manual calls
and WhatsApp drafts stay under the user's control.

### Shop reporting

Reports use shop-local date boundaries and the last confirmation available
before the next day. Discounts and delivery charges follow orders accepted
in the selected period. An older order can affect closing debt without
counting as a new order. Receipts use their original payment dates, including
later corrections. Tracking controls whether the query includes payment data.
The browser refreshes the authorised summary before each PDF or Excel download.
The current query streams historical orders to calculate balances. Review
query times for high-volume shops before increasing the reporting workload.
