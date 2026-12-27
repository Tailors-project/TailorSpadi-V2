# Phase 3 stabilization results

27 December 2026 · Local verification of the working tree based on 77c5c6a

**Keep production approval open.** The two defects from the [original 108-decision audit](phase-3-acceptance-audit.md) were corrected. The following results cover the changes and selected regressions. They do not certify every branch of all 108 decisions.

## Changes verified

| Decision | Result and evidence |
|---|---|
| 3, 108 | Payment-only revisions disappear when tracking is off. The remaining documents keep their numbers, even when this leaves gaps. PaymentTests checks owner and buyer views, current and superseded flags and restoration. The browser test selected V1, failed a background refresh, retried and reprinted V1. |
| 34, 36, 83 | The cancelled garment lost its fabric reminder while the active garment retained it. The declined order showed neither fabric nor measurement prompts. Historical receipt details remain available. |
| 43, 45 | The reschedule alert includes the new date, customer-facing reason and garment number. The custom-work walkthrough checked the customer's actual inbox. |
| 44 | WorkshopTests covers overdue, today, tomorrow, two, seven and eight days ahead with missing measurements. |
| 49 | The Docker Mailpit inbox received a new order for the shop and an acceptance with order and preference links for the customer. After opt-out the customer still received in-app updates and their email list stayed unchanged through another order and decline. No production provider was used. |
| 75 | A failed shop-unit lookup now blocks production-sheet output. The browser test confirmed that retry recovers the sheet. |
| 100, 105 | The browser checked today, week, month, year and custom periods against the same order. The exported delivery workbook showed ₦20,000 due. With tracking off the other workbook showed ₦45,000 order value and ₦5,000 discount without a payments section. Local-midnight and closing balance calculations have separate unit coverage. |
| 102 | A disposable PostgreSQL database was reverted to the pre-orders schema with an existing shop, customer, profile, style and cart. Legacy style snapshots had no provider. After migration and a second migration attempt, the two-shirt cart retained the profile, 81.28 cm chest, instructions and ₦36,000 total. The shop retained the undecided fabric setting, pickup-only default, tracking on and no default deposit. Saving the review cleared the prompt. A separate test checked that a new shop skips it. |

Two independent code reviewers examined the backend and UI. Their findings led to the new-shop review fix, preservation of document selections on refresh, blocking print when units are unavailable, and a correction to the email link assertion. The backend reviewer also flagged a midnight race in the reminder test. The test now runs relative to noon in Lagos.

## Verification scope

- The API was published in Release mode. The admin, shared, backoffice and storefront workspaces built. The EF Core Relational reference and lock files now agree on 10.0.5. The updated integration build did not report MSB3277.
- The backend unit suite passed 157 tests and the frontend suite passed 100 tests. All 20 distinct targeted PostgreSQL tests and eight browser tests passed across runs. These totals use the latest result per test, not a single uninterrupted run.
- The first integration run passed 17 of 19. The first build overlapped changes to onboarding and the legacy fixture. Both cases passed with the updated code. The new reminder test initially used a future-dated login token and received a 401. It passed after authenticating before the clock change and passed again after the noon adjustment. The results are in `stable.trx`, `stable-final.trx`, `stable-reminders.trx` and `stable-calendar.trx` under `artifacts`.
- The first browser run passed seven of eight. The custom-work journey passed in isolation using the original application timeout. See `stable-browser.log`, `stable-custom.log` and `stable-custom-final.log` under `artifacts`.
- The responsive checks exercised 320, 360, 375, 390, 412, 430, 768, 1024, 1280, 1440 and 1920 CSS pixels at selected checkpoints. They cover page width in Edge, including a mocked admin gallery session. Multi-garment pages now offer a shortcut to the total and actions. No physical keyboard, device or print-hardware claims are made.
- The local host ran short of memory during concurrent image builds. The browser checks used host-built release output mounted into the local Compose containers. A gateway startup 502 and a later custom-design submission timeout required an isolated repeat. The application timeout was unchanged. Recheck cold starts and submission latency on the intended release image.
- Local logs and test result files use the prefix `artifacts/stable-`. The [README](../README.md) describes local Mailpit and responsive test settings. The inbox may contain private links. Do not publish it.

## Before production

Run the exact deployable images from a clean build. Recheck the original matrix's remaining partial paths, including delivery exceptions, report exports across periods, measurement validation and cross-shop access. Verify the chosen SMTP provider and physical Android and iOS devices during pre-production as agreed. Payments remain manual, with no gateway or automatic payment messages.
