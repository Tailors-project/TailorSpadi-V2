# TailorSpadi project master plan

TailorSpadi gives a tailoring business a branded online shop and a private workspace. A customer can choose a style and supply measurements online, or a tailor can record the same details for a walk-in. Both paths lead to one order that the team can track from cutting to pickup or delivery.

**Current position:** Modules 1–5 cover onboarding, catalog publication and a shop-specific cart with measurements. Phase 2 ends at garment review. Module 6A adds order placement, snapshots, walk-in entry and owner decisions. Module 6B adds reusable wearer profiles, measurement history, private shop templates and garment fabric records. Production tracking and subsequent modules remain planned. [Local setup and walkthrough](../README.md)

## Phase 1 — Establish the platform

| Module | Deliverable | Completion check |
| --- | --- | --- |
| **1. Project foundation** | One .NET 10 API, PostgreSQL 17, and three React apps for the storefront, business backoffice and platform administration. A local HTTPS gateway routes requests to each app. | From a clean checkout, the documented setup builds the solution, applies migrations, serves all three apps and passes the API health checks. |
| **2. Identity and business onboarding** | Global accounts, tenant memberships, customer registration, password recovery and separate administrator sign-in. A tailor saves business details and branding, then claims a permanent subdomain. | An owner resumes a saved draft, completes it once even after a retry, and signs in at the new business address. Another business's workspace stays private. |

Scope and setup details are in the [foundation specification](module-1-specification.md), [identity and onboarding contract](module-2-api.md) and [local setup guide](../README.md).

## Phase 2 — Open the shop and prepare an order

| Module | Deliverable | Completion check |
| --- | --- | --- |
| **3. Public storefront** | A branded homepage, searchable and filterable style listing, and style detail pages with photos, price, availability and production time. Establish the tenant-owned catalog and its public read API. | With sample catalog data, a shopper can find a published style and open its details. A new shop shows an empty catalog. An unpublished style stays private even through a direct link. |
| **4. Catalog management** | The tailor manages Module 3's catalog in the backoffice. They can organize categories, set prices and availability, reorder images, feature styles and control publication. | An owner creates and publishes a style, sees it on their storefront, then unpublishes it. A second shop's catalog is unaffected. |
| **5. Customers, measurements and cart** | Customer profiles, addresses, named measurement sets with units, and walk-in customer records. A shop-specific cart holds styles, quantities, measurements and instructions. The server calculates totals. | A shopper adds a style as a guest, signs in and retains it once. They can select measurements for checkout. Their cart at another shop stays separate. |

### Agreed storefront and cart experience

**Phase 2 regression checks on 24 December 2026.** The two-shop HTTPS journey passed through garment review on a second device, price confirmation and withdrawal of a style. All 16 targeted integration tests passed. Module 6 starts with order placement. [Verification scope and results](phase-2-testing-guide.md#local-verification-on-24-december-2026)

**Verified locally on 10 December 2026.** The solution built with zero warnings. All 130 C# unit tests, 80 PostgreSQL integration tests, 61 frontend tests and both HTTPS browser journeys passed. The database checks covered fresh installation and an upgrade with existing records. The shopping journey published a garment, added it on mobile, converted the guest cart at registration and reopened the measured cart on a second device. The responsive review covered 390 px and 1280 px layouts. [Browser journey](../tests/browser/phase-two.spec.ts) · [Migration tests](../tests/TailorSpadi.IntegrationTests/MigrationTests.cs)

- **Catalog publishing (Module 4).** Every new style starts as a draft. From the backoffice, the tailor can preview its photos, price and measurement requirements as shoppers will see them. Preview is private to authorized catalog managers for that shop. The style becomes available in the public catalog and at its storefront URL only when the tailor selects **Publish**.
- **Save and resume (Module 4).** Let the tailor select **Save draft** with incomplete details and later reopen it from the backoffice catalog. Restore the saved fields and photos. Check required fields on **Publish** and identify anything the tailor still needs to complete.
- **Draft autosave (Module 4).** Save draft edits automatically. Show **Saving…** while edits or photo uploads are pending and **Saved** once the server confirms all current changes are stored. If saving fails, keep the edits in the editor and offer **Retry**. Autosave updates the private draft; publishing remains a separate action.
- **Mobile preview (Module 4).** Before publishing a new style or pending edits, let the tailor preview its card in the two-column mobile catalog and open its mobile detail page. Use the storefront layouts so the preview shows the actual photo crop, price and measurement requirements.
- **Catalog photo crop (Module 4).** Let the tailor adjust the main photo’s framing for the catalog card and see the result in the mobile preview. Save the crop with the style draft. Publishing applies that framing to the card and preserves the full photo on the style detail page.
- **Style photos (Modules 3–4).** Upload and reorder multiple photos for one style. The first photo is its cover. Shoppers can browse the photos from the catalog card or detail page.
- **Editing a published style.** Save edits as a private draft. Shoppers continue to see the last published version in both the catalog and the style detail page. When the tailor selects **Publish changes**, both views switch to the revised photos, price and measurement requirements together.
- **Review before publishing edits (Module 4).** Lead with the style name, for example **Review changes to Linen Senator**. Compare the saved draft with the live style and list changed fields with their current and proposed values, including additions and removals. Let the tailor return to editing or confirm **Publish changes**.
- **Discard unpublished edits (Module 4).** For a published style with pending edits, ask **Discard unpublished changes to Linen Senator?**, using the actual style name. Cancel keeps the draft. Confirm restores the editor to the live version and returns the catalog status to **Published**. An in-flight autosave must not restore discarded edits.
- **Backoffice catalog status (Module 4).** Label each style **Draft** when only a private version exists, **Published** when the live version is current, or **Published with pending edits** when saved draft changes differ from the live version. After **Publish changes** succeeds, return the label to **Published**.
- **Status filter (Module 4).** Let the tailor filter their backoffice catalog by any of the three status labels. Selecting **Published with pending edits** shows only live styles with saved changes awaiting publication. Clearing the filter shows styles across all statuses.
- **Style availability (Module 4).** The tailor sets **Available to order** for the whole style and publishes the change.

- **Shop entrance.** The header identifies the shop by name and logo. The homepage introduces the collection and provides **Browse styles** and the shop’s contact action.
- **Rotating gallery (Modules 3–4).** Show up to six published styles with photos, prioritizing featured positions and filling remaining slots with recent styles. When only one style qualifies, rotate its photos.
- **Shop collection (Module 3).** Below the gallery, show published styles newest first. Shoppers can load more styles or open the full catalog. Styles without photos still appear in the collection.
- **Empty shop (Module 3).** When the shop has no published styles, show **Our collection is coming soon** in place of the catalog links and style sections. Show **Contact the tailor** when the business has a public contact method. A shop whose styles are all drafts uses this same homepage.
- **Contact the tailor (Module 3).** Open a WhatsApp chat when the shop has a public WhatsApp number. Otherwise, open the phone dialer with the shop’s public phone number. Hide the button when neither number is public.
- **WhatsApp style inquiry (Module 3).** From a published style page, open WhatsApp with an editable draft that includes the style name and its public URL on the current shop’s host. The shopper reviews the message and taps Send in WhatsApp.
- **Share style (Module 3).** On each published style page, offer **Share style** alongside **Contact the tailor**. Open the device’s share menu with the style name and its public URL on the current shop’s host. When sharing is unavailable, offer **Copy link** and confirm once the link is copied.
- **Unpublished style link (Module 3).** If a visitor opens an old link after the tailor unpublishes the style, show **Style unavailable** with a **Browse styles** button leading to the same shop’s catalog. Keep the garment’s photos and price private.
- **Mobile catalog.** Show two cards per row with a garment photo, style name and price. The detail page shows more photos and estimated production time.
- **Return to browsing.** When a shopper opens a style and taps Back, restore that shop’s catalog with the same search, filters, sort order and scroll position. For example, a shopper browsing available shirts returns to the same row of shirts.
- **No matching styles.** When a search has no results and filters are active, offer **Clear filters**. Clear all active filters, keep the search text, and refresh the results. If the search still has no matches, let the shopper edit the search term.
- **Catalog availability filter.** On mobile, place an **Available to order** toggle directly above the two-column product grid. It starts off so shoppers see all published styles. One tap shows only styles marked available to order. Tapping again clears the availability filter and preserves the shopper’s other filters.
- **Catalog editor.** Tailors choose whether a style requires measurements and select the fields it needs, such as chest and sleeve length for a shirt or waist and inseam for trousers. When a customer selects a saved profile, the cart asks only for required values missing from that profile.
- **Style detail.** Guests can add an available garment directly. Show the measurement reminder only for styles with required fields.
- **After adding to cart (Module 5).** Once the item is added successfully, keep the shopper on the style page. Show a brief **Added to cart** confirmation with a **View cart** action so they can open the cart or continue browsing.
- **Header cart (Module 5).** Show a cart button on every storefront page for the current shop. Its count is the sum of garment quantities in that shop’s cart. Two shirts and one dress display **Cart (3)**. Update the count when quantities change and open that shop’s cart when the shopper selects the button.
- **Empty cart (Module 5).** Show **Your cart is empty** with a **Browse styles** button that opens the current shop’s catalog.
- **Returning guest (Module 5).** When a guest closes the browser and later reopens the same shop in the same browser on that device, restore their cart. Recheck prices and availability, flag changes on the affected items, and keep other shops’ carts separate. Verify by closing and reopening a cart after the tailor changes an item’s price.
- **Signed-in cart (Module 5).** Store one cart per customer per shop on the server. A shopper who adds a garment on their phone can sign in to the same shop on a laptop and see its quantity, selected measurement profile and instructions. Verify that a quantity change on the laptop appears when the phone reopens the cart and that the customer’s cart at another shop stays separate.
- **Guest cart merge (Module 5).** On sign-in, merge the guest cart into the customer’s saved cart for that shop once. Combine quantities into one line only when the style, measurement profile and garment instructions match. Keep distinct selections on separate lines. Verify that one matching guest shirt plus two saved shirts gives a quantity of three, even after a retry. A shirt with its own “Add a chest pocket” note stays on a separate line.
- **Customize one (Module 5).** On a cart line with quantity two or more, offer **Customize one**. Move one garment to a separate line, carrying over its measurement profile and instructions so the shopper can edit that garment independently. For three matching shirts, the result is two on the original line and one editable shirt. Splitting alone preserves the total quantity and price.
- **Undo removal (Module 5).** Immediately after a shopper removes a cart item, offer **Undo**, including when they remove the last item. Restore the same item with its quantity, measurement profile and garment instructions. Update the header count and cart total.
- **Unavailable style.** A published style marked unavailable remains visible with **Currently unavailable** and a disabled **Add to cart** action. Publishing it as available restores ordering. Unpublishing it removes its public listing and details.
- **Cart.** For each garment that needs measurements, **Add measurements** lets a signed-in customer select a saved profile or create one. A guest signs in and returns to that same item with its style and quantity intact. Module 6 permits pending measurements at submission and requires them before production starts on each garment.
- **Price changes (Modules 5–6).** If a garment’s published price changes after it enters the cart, show the previously accepted price and the new price beside that item. Let the shopper accept the new price or remove the item. Recalculate the cart total after either action. At submission, verify prices on the server. If a price has changed again, return the affected item for confirmation before creating the order.
- **Unpublished styles (Modules 5–6).** If a tailor unpublishes a style already in a cart, keep its line visible, label it **Unavailable**, and offer **Remove**. For a mixed cart, show the total for available garments and a button such as **Continue with 2 available items**. Recheck availability on the server before creating the order. After successful checkout, remove the purchased items and leave unavailable garments in the cart. If every item is unavailable, disable checkout.
- **Garment instructions.** Each cart item has an optional **Instructions for this garment** field. Show the note beside that garment during order review and save it with the order item on submission.
- **Matching garments.** Each cart item offers **Add another like this**. Add one garment on a separate line with the same style. Start the new garment’s instructions blank and keep the original note on its own line. For made-to-measure garments, let the shopper choose the new line’s measurement profile. Keep both lines distinct through review and submission so the tailor can match each garment to its measurements.
- **Measurement units.** Customers can enter measurements in inches or centimetres. Show the selected unit beside every field. Switching units converts existing values so the physical measurement stays the same (32 in = 81.28 cm).
- **Measurement privacy.** Customers own their saved profiles and can reuse them across shops. Selecting a profile in the cart keeps it private. On submission, each order item stores and shares with that tailor only the measurement fields required for that garment, with their units. All other profile fields stay private. Walk-in measurements recorded by a tailor stay within that business.

- **Order review.** For each garment, show the receiving tailor and the exact measurement names, values and units that will be shared on submission. A customer can choose **Change profile** for one garment and immediately review its updated values. Keep the other garments’ selections. If the replacement profile lacks a required value, ask for it before submission.

## Phase 3 — Make, track and fulfill garments

[108 agreed decisions, proposed implementation sequence and acceptance tests](phase-3-requirements.md). Modules 6A and 6B cover submission, acceptance, wearers, measurements and fabric. Modules 6C–7D remain planned. Existing shops upgrade without repeating onboarding. Manual payments cover customer orders and separate alteration balances. Platform subscriptions remain separate.

| Module | Deliverable | Completion check |
| --- | --- | --- |
| **6. Orders and production** | Online and walk-in orders, custom quotations, per-garment snapshots, measurements, fabric, approvals, production, alterations and printable documents. | Accept a pending online order and create an accepted walk-in order. Check independent garments, measurement and fabric prerequisites, cancellation history, quote expiry and private production sheets. Later profile edits leave snapshots intact. |
| **7. Manual payments, fulfillment and notifications** | Optional payment records, deposits, corrections, partial pickup and delivery, live timelines, in-app and email alerts, manual WhatsApp sharing and PDF and Excel summaries. Tailors collect funds independently. No payment gateway or refund tracking. | Correct a payment without losing history. Verify release warnings, delivery fee approval, partial handover and email retries. Reconcile reports and hide payment details when tracking is disabled. |

**Tailor’s order view (Module 6).** For each garment, show its style, selected options (such as fabric, color and size), required measurements with units, and the shopper’s instructions together. Preserve submitted values and show the latest authorised corrections. Mark prior document versions **Superseded**. Existing QR codes open current authorised garment details. Matching shirts with different measurements or instructions appear as separate items.

## Phase 4 — Operate the businesses and the platform

| Module | Deliverable | Completion check |
| --- | --- | --- |
| **8. Staff and business dashboard** | Owners invite staff and assign permissions for catalog, customer, order, production and payment tasks. The business dashboard shows work by stage, overdue orders, upcoming deliveries and revenue. | A cutter can update an assigned production stage while payment management remains restricted. Deactivating that membership removes access. Dashboard totals reconcile with that shop's orders and payments. |
| **9. Platform administration and subscriptions** | Platform administrators manage tenant status, review platform activity, and configure plans, subscription states and usage limits. Define how limits apply to existing businesses. | An administrator can suspend a shop and its active sessions lose access. A configured plan limit takes effect at the relevant business action. Tenant owners cannot open platform management. |

## Phase 5 — Prepare for production

| Module | Deliverable | Completion check |
| --- | --- | --- |
| **10. Production readiness** | Review tenant isolation, permissions, performance, storefront SEO and failure recovery. Prepare wildcard DNS and TLS, secrets, migrations, monitoring, database and image backups, and a deployment runbook. | In a production-like environment, rehearse an upgrade, restore the database and images, and complete an order through delivery. Record results, remaining risks and the release decision. |

## How to close a module

Demonstrate its completion check through the normal user flow. Record the relevant build and test results, migration steps and outstanding issues before marking it complete. For changes to business data, verify the flow with two tenants. For schema changes, verify both a fresh database and an upgrade. Use the existing layered backend and shared frontend session handling throughout. [Architecture](architecture.md) · [Coding standards](coding-standards.md) · [Verification commands](../README.md#verification)
