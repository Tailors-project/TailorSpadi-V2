# Phase 3 testing guide

Test **one order for two shirts**. Keep using the same order through step 7. All payments are pretend entries. **Never send money.**

## Before you start

1. Open your test shop. If you need to create it, see [Setup](#setup).
2. Sign in as **Owner** at `/login`. In a private window on the same shop, register **Ada** at `/register-customer` or sign in at `/customer/login`. Use fictional details.
3. Save a copy of the [Excel tracker](phase-3-test-tracker.xlsx). Open **Cases**. After each step, choose **Pass** if every check matches, **Fail** if something is wrong or **Blocked** if you cannot continue. Leave untried steps as **Not run**.

## Quick test

### S01 · Owner — Set up the shirt

Check **Payments** and **Orders → Pickup and delivery settings**. Create a style called **Linen shirt**. Add a test photo, set the price to **₦9,000**, allow **5 days**, require **Chest** and choose customer-supplied fabric. Publish it.

**Check** that tracking starts on, deposit is off, pickup is the only option and a new style starts with sewing only. Ada should see that she supplies the fabric.

### S02 · Ada — Order two shirts

Add **2** Linen shirts to the cart. Choose to give measurements later, request a future date and select **Place order** once. Open **My orders** and copy the order number.

**Check** for one order awaiting approval, **₦18,000** total and **Measurements pending** on both shirts. The date is still a request. There should be no payment or subscription prompt.

### S03 · Owner — Accept the order

Open **Orders** and find Ada’s order. Check that the suggested dates are five calendar days from today. Change one date, select **Apply date to all garments**, then **Accept order**.

**Check** for two different garment numbers, the same confirmed date and a starting production stage on each. Refresh Ada’s **My orders** to see the acceptance.

### S04 · Owner — Prepare only the first shirt

On shirt 1, open **Edit measurements and fabric**. Enter **Tola Ade**, Chest **34 1/8 inches** and confirm fabric received. Leave shirt 2 blank. Select both and try **Ready for collection**.

**Check** that only shirt 1 can proceed. Shirt 2 should explain what is missing. Only shirt 1 belongs to Tola, and Ada still owns the order.

### S05 · Owner — Finish the second shirt

Enter Chest **38 inches** on shirt 2. Mark it **Ready for collection** and confirm fabric received when prompted.

**Check** that both shirts are ready even though nothing has been paid. Open Ada’s notifications and check that the new message identifies shirt 2. For local test emails, open [Mailpit](http://127.0.0.1:8025).

### S06 · Owner — Record ₦5,000 and hand over one shirt

Choose **Record payment** and save **₦5,000** once. Select only shirt 1 for pickup. Try to confirm without acknowledging the debt. Then acknowledge **₦13,000** outstanding and confirm pickup.

**Check** that the first attempt was blocked. After confirmation, the order is partially fulfilled and still owes **₦13,000**. The history shows which shirt was collected, who recorded it and when.

### S07 · Owner — Hand over shirt 2 and clear the balance

Confirm pickup of shirt 2 after acknowledging the debt. Find the order in **Workshop → Archive**. Open **Payments** and check that **₦13,000** is still due. Choose **Pay full balance**, verify **₦13,000**, then **Save payment**.

**Check** after refreshing that the order stays archived and shows **₦18,000 paid** and **₦0 owed**.

## If something goes wrong

In the tracker, write what happened and add a screenshot with private details hidden. For example, “S06, owner, order 123, phone at 360 px. Pickup succeeded without confirming the debt.” If a save appears stuck, refresh and check the history before trying again.

## Full testing

The seven steps cover one pickup order. For full acceptance, work through the remaining groups below. Open one group at a time. **D** links each case to the [108 decisions](phase-3-requirements.md). Use the **Widths** sheet for screen sizes.

## Setup

<details>
<summary>Set up Docker, test accounts and sample orders</summary>

1. Use a local test database and fictional accounts. For first-time setup, follow the [Windows instructions](../README.md#local-setup-windows--powershell) through the database update. Use the Mailpit command below for the final startup. For repeat testing, first confirm you have the intended code, migrations and local configuration.
2. From the repository root in PowerShell, start the stack and check readiness. On a machine with limited memory, build and test sequentially.

```powershell
docker compose -f compose.yaml -f compose.mailpit.yaml up --build -d --wait
(Invoke-WebRequest -UseBasicParsing https://tailorspadi.localhost:8443/health/ready).StatusCode
```

3. Expect **200** and a working [platform homepage](https://tailorspadi.localhost:8443/). Open [Mailpit](http://127.0.0.1:8025) in another tab. If either fails, mark dependent cases **Blocked**. Check service state and recent logs before retrying. Keep messages, reset links and credentials private.

```powershell
docker compose -f compose.yaml -f compose.mailpit.yaml ps
docker compose -f compose.yaml -f compose.mailpit.yaml logs --tail 50 api mailpit gateway
```

4. Register two owners at [tailor registration](https://tailorspadi.localhost:8443/register). Complete onboarding for **Shop A** and **Shop B**. Record both assigned shop URLs. Use separate browser profiles for each owner and shopper. Two tabs in one profile share a session.
5. Use the paths below on **Shop A’s host**, unless the case specifies otherwise. Use unique test email addresses for each run. For example, replace RUN in `ada-RUN@example.test` with today’s date and a sequence number.

| Role | Where to start | Preparation |
| --- | --- | --- |
| Owner A | `/login` → `/backoffice` | Add a recognizable shop logo and fictional contact details. Create the two published styles below. |
| Ada, ordering customer | `/register-customer` then `/customer/login` | Use a test phone and delivery address. Leave email updates on initially. |
| Second customer | Shop A, separate account | Use for access checks. Never share Ada’s password or session. |
| Owner B | Shop B’s `/login` | Publish a similarly named style at a different price to expose cross-shop mistakes. |
| Platform administrator | Platform `/admin/login` | Use an authorized local test admin for the admin checks. See [admin setup](../README.md#create-the-first-local-platform-admin). |

### Test data and order rules

- Publish **Linen shirt** at ₦9,000, five production days, required field **Chest**, customer supplies fabric. Publish **Lace gown** at ₦50,000, seven days, required field **Bust**, tailor supplies fabric. Include ₦15,000 fabric in the gown price. Add a test photo to each.
- Start with pickup only, payment tracking on and no default deposit. Record the initial settings and dashboard totals. Use Lagos dates. Choose valid future dates unless instructed otherwise.
- **Fresh shirt order** means Ada orders two shirts with no added fees or discounts. **Fresh gown order** means two gowns with Bust 36 in. The owner accepts and confirms dates. Use a new order for each independent case unless it names an earlier case. For owner actions use **Orders → open the order**, then **Order actions** for changes. For buyer actions use **My orders**. Record order and garment numbers. Use S03–S05 to prepare work when a case requires Ready. For a single garment use quantity 1. For delivery cases choose delivery at checkout.
- Payments are **manual records of fictional money received outside TailorsPadi**. Never transfer real money. Never send a WhatsApp message or make a real call. Use only test photos. Keep production SMTP disabled.
- For repeatable comparisons, use a fresh shop or record the before/after difference. Separate the payment, cancellation and reporting examples. They deliberately use different balances.

</details>

## Smoke test

<details>
<summary>S01–S07 · Review the same seven checks with decision numbers</summary>

Follow one pickup order in both browser profiles. Keep both notification centres available. Save a screenshot of each result and reload both views after each change.

| Case | D | Action | Expected result |
| --- | --- | --- | --- |
| S01 | 1, 14, 53, 90, 94 | Before changing defaults, Owner A opens **Payments**, **Orders → Pickup and delivery settings** and a new style draft. Ada opens the published shirt. | Tracking starts on, default deposit is off, pickup is the only method and a new draft defaults to sewing only. The shirt explains that the customer supplies fabric. |
| S02 | 1, 15, 22, 40 | Ada adds two shirts, chooses to provide measurements later, requests a date and selects **Place order** once. | Total ₦18,000. No online payment or subscription prompt. One pending order appears with two **Measurements pending** messages. The requested date is a preference. |
| S03 | 26, 41, 42, 65 | Owner opens **Orders**, finds Ada, checks the suggested dates, changes one and selects **Apply date to all garments**. Accept. | Defaults are five calendar days after acceptance. Both garments receive the confirmed date, separate numbers and an initial production stage. Ada sees acceptance. |
| S04 | 23, 24, 69, 84, 85 | Open **Edit measurements and fabric** on shirt 1. Set wearer Tola Ade, enter Chest 34 1/8 in and confirm receipt. Leave shirt 2 incomplete. Select both and try **Ready for collection**. | Shirt 1 can proceed. Shirt 2 stays blocked with a reason. Only the first garment changes wearer. Ada remains responsible for the order. |
| S05 | 4, 28, 46, 85 | Enter Chest 38 in for shirt 2. Confirm customer fabric receipt while moving it to Ready. Check the customer inbox. | Both garments are ready while unpaid. The notice identifies the newly ready garment. No payment is required to produce it. |
| S06 | 2, 5, 27, 61 | Record ₦5,000 on the order. Select only shirt 1 for pickup. Try without confirming the debt, then acknowledge and confirm collection. | Release requires acknowledgement of ₦13,000. The order becomes partially fulfilled. The order balance remains ₦13,000. Handover identifies the garment, actor and time. |
| S07 | 5, 8, 10, 13, 99 | Collect shirt 2 with acknowledgement. Find the order in **Workshop → Archive** and **Payments**. Use **Pay full balance**, check the amount and save. | Fulfilled debt remains visible until settled. The shortcut fills ₦13,000. Total receipts become ₦18,000 and balance becomes zero. The order stays archived. |

</details>

## Orders, profiles and materials

<details>
<summary>A01–A10 · Test orders, measurements and fabric</summary>

| Case | D | Action | Expected result |
| --- | --- | --- | --- |
| A01 | 15, 34, 37 | Submit two separate pending orders. Ada cancels one immediately. Owner declines the other with “Fully booked”. Reload and inspect history and Archive. | Cancelled and declined orders remain distinguishable. Cancelled total is zero. The decline reason is visible. Neither shows a pending fabric or measurement task. |
| A02 | 16, 17, 42, 71 | Under **Customers**, create walk-in Bola and two wearer profiles. Use **New order** for a private three-piece design with quantity 2, agreed unit price, photo, wearer, measurements and instructions. Try saving without a date, then supply one. Repeat for phone and WhatsApp orders entered by the tailor. | Dates are required. Owner-entered orders are accepted immediately. Each piece has its own number. The item never appears in the public catalog. Shop B cannot find the wearers. |
| A03 | 22, 69, 70, 72 | Ada creates “Wedding” for Tola Ade and saves Chest 37 1/8 in. Use **Customize one** on a two-shirt cart to assign it to one garment, leaving the other for Ada. Submit, then edit the saved value to 38. | The submitted snapshot still shows Tola and 37.125 in. The profile shows 38 by default and the earlier value in history. The other shirt belongs to Ada. |
| A04 | 73 | Use staged profiles just before and at the one-year anniversary. Select each at checkout. Test confirm, edit and provide later on separate copies. | Only the due profile prompts review. Confirmation refreshes its date. Editing saves a revision. Deferral leaves production blocked. If no dated fixture is available, record Blocked for the UI branch. |
| A05 | 74, 75, 82 | Enter 36 in, then tap ¼, ½ and ¾. Enter 37 1/8 and switch to cm and back three times. Save. Change the shop preference to cm and compare preparation, history and a sheet. | Shortcuts reach 37.5. The second value returns to 37.125 in without drift. Display units follow the relevant preference. Source values remain intact. |
| A06 | 76, 77, 78, 79, 80 | Owner opens **Measurements**. Rename, add and delete templates, add a guide, and enter Chest and chest. Apply a template to a catalog style and custom work. Change one garment’s fields. Check Shop B and admin. | Starter templates are editable and private. Duplicate fields are rejected or consolidated. An override affects only that garment. Unit-aware hints remain empty examples. Platform admin has no template editor. |
| A07 | 80, 81, 82 | Try blank required fields, text, zero, negative, 1/0, decimal, eighth and an unusually large positive length. Cancel the warning, change unit, then explicitly confirm a valid unusual value. | Invalid lengths never save. Required blanks remain pending. Unusual values prompt review and permit correction or confirmation. Examples do not become measurements. |
| A08 | 83, 84, 85, 86, 87, 88 | On customer fabric use **Add fabric details**. Add type, colour, quantity, unit, private note and photo. Record receipt. Try each leftover disposition on separate pieces and leave another blank. | Receipt retains time and actor. Details persist. No leftover choice blocks completion. No inventory deduction, reuse or reminder is created. |
| A09 | 89, 90, 91 | Compare both published styles in the cart. Try changing the advertised provider at checkout. Create a separate combined-price style. | Shirt excludes fabric. Gown shows ₦35,000 sewing plus ₦15,000 fabric, total ₦50,000. Combined pricing also works. Exceptions require custom work or discussion. |
| A10 | 101 | Accept custom work with an undecided provider. Try skipping to Ready before measurements, then after measurements. Confirm customer supply without receipt, then confirm receipt. Repeat with tailor supply. | Unknown supply blocks production. Customer supply still needs receipt. Inline receipt unlocks complete work. Tailor supply needs no customer receipt. |

</details>

## Quotes, changes and workshop

<details>
<summary>W01–W10 · Test quotes, changes and workshop stages</summary>

| Case | D | Action | Expected result |
| --- | --- | --- | --- |
| W01 | 18, 19, 20, 21 | Ada opens **Custom designs → Request a design** and sends a reference, description, measurements and preferred date. Quote ₦55,000 per item, then revise to ₦50,000. Accept the latest from two tabs. | Default validity is seven days. Earlier terms are superseded. Exactly one accepted order carries the agreed price, date and photo without another approval. |
| W02 | 18, 19, 20 | Submit another design with deferred measurements. Decline the quote. Separately use an expired quote, try accepting it, then have the tailor extend or resend. | Decline creates no order. No in-app counteroffer. Expired terms cannot be accepted. The revised valid offer can be accepted once. |
| W03 | 25, 26, 28, 29 | Move a prepared garment through Cutting, Sewing, Fitting, Finishing, Quality check and Ready. Try moving back without a reason, then give one. Correct a locked measurement with a reason. | Stage and order progress agree. Backward changes and post-start measurement corrections require reasons and retain previous values. Production prerequisites also apply to stage skips. |
| W04 | 35, 38, 39 | On a fresh accepted order, request cancellation of one garment with a reason. Try updating both stages. Withdraw. Repeat and have the tailor decline with a reason. | Only held work pauses. Withdrawal and refusal restore its previous stage. The other garment remains editable. Both parties see the decision. |
| W05 | 36, 37 | Approve one garment cancellation on a fresh shirt order. On another order have the tailor cancel the whole order with a reason. Try cancelling a collected piece. | First total becomes ₦9,000. Only the surviving piece can show pending work. Whole cancellation needs confirmation and visible reason. Collected pieces are protected. |
| W06 | 43, 45 | Reschedule garment 2 to a future date and give “Fitting moved”. Check Ada’s live inbox, order history and Mailpit. | No buyer approval is required. History shows old and new dates. The alert identifies the new date, reason and garment 2. |
| W07 | 44, 98, 99 | Prepare work due yesterday, today, tomorrow and in 2, 7 and 8 days using the isolated reminder test below. Mark an active order urgent. Filter Workshop, then finish or cancel work. | Buckets contain 1 overdue, 1 today, 1 tomorrow and 2 upcoming. Day 8 is excluded. Blockers remain visible. Closed work leaves reminders. Only staff control urgency and see the dashboard flag. No automatic express fee. |
| W08 | 95, 96 | Propose ₦1,000 embroidery on a fresh shirt order. Decline, then propose ₦2,000 and approve. Propose revised instructions. Attempt to edit a collected garment. | Totals move from ₦18,000 to ₦18,000 to ₦20,000. History retains actor and decisions. Unapproved instructions do not apply. Collected work uses an alteration. |
| W09 | 97 | Repeat a previously paid and discounted order as customer and tailor. Change the published price and unpublish a style before another attempt. Repeat private custom work too. | Editable copies recheck current prices and availability, wearer, measurements and fabric. Private work needs fresh agreement. No receipts, discount, progress or old dates transfer. |
| W10 | 66, 99 | Search active and archived work by customer, phone, wearer, order number and printed garment number. Combine stage, due date, urgency and balance filters. Repeat on a later page. | Matching records open the correct garment in the correct shop. Archived debt stays discoverable. An active alteration remains in the workload. |

</details>

## Manual payments and reconciliation

<details>
<summary>P01–P06 · Check payment records and balances</summary>

Use a fresh accepted order for each case. For P01–P02 only, keep the same order. Compare the owner and customer screens after each save.

| Case | D | Action | Expected result |
| --- | --- | --- | --- |
| P01 | 2, 6, 8, 10, 12 | On a ₦100,000 gown order, record ₦20,000 using amount only. Add ₦30,000 with method and private note under **More details**. Check Ada’s view, notifications and Mailpit. | Unpaid becomes partially paid. Received ₦50,000, due ₦50,000. Owner history records actor and time. Ada can read her own amounts without editing or seeing private notes. No payment alert or email. |
| P02 | 7, 9, 10, 11 | Correct the ₦30,000 entry to ₦25,000. Try without a reason first. Try paying ₦55,001, then use **Pay full balance**. | History retains +₦30,000, −₦30,000 and +₦25,000. Received ₦45,000, due ₦55,000 before settlement. Excess entry is rejected and correct amount offered. Full settlement leaves zero. No credits or refunds are booked. |
| P03 | 3, 6, 13 | Record a payment, open reports and documents, then disable tracking in another tab. Refresh both accounts and export again. Re-enable. | Payment controls, history and money-received summaries disappear, including from downloads. Order prices remain. Records return unchanged. Shop B is unaffected. |
| P04 | 4, 93, 94 | Set a 30% default, accept a new ₦100,000 order, change the deposit to ₦20,000, record ₦5,000 and remove the request. Restore no default. | Request goes from ₦30,000 to ₦20,000. After payment ₦15,000 remains toward deposit and ₦95,000 toward total. Removing the request preserves receipts. Production is allowed throughout. |
| P05 | 36, 92, 103 | On two ₦50,000 gowns with no delivery fee request ₦60,000 deposit, record ₦50,000, apply a ₦10,000 fixed discount and cancel one gown. Separately test a 10% discount on ₦100,000 with ₦5,000 approved delivery and try a discount above 100%. | Remaining discount ₦5,000, revised total and deposit ₦45,000, received ₦50,000, due zero, excess ₦5,000 flagged for external settlement. Percentage case totals ₦95,000. Excess discount is rejected. |
| P06 | 2, 9, 13 | Leave ₦5,000 outstanding. Open two owner tabs at the same revision. Confirm the last ₦5,000 in both, then reload and compare the dashboard. | Only one final receipt is posted. Balance is zero, with no duplicate payment, credit or inflated receipts. |

</details>

## Pickup, delivery and alterations

<details>
<summary>F01–F08 · Test pickup, delivery and alterations</summary>

For delivery cases set **Orders → Pickup and delivery settings** before submitting a fresh order. Enter a fictional address. Use two ₦9,000 shirts and no discount. Settle or acknowledge any outstanding balance at handover. Restore pickup only afterwards.

| Case | D | Action | Expected result |
| --- | --- | --- | --- |
| F01 | 53, 54, 55, 56 | Offer both methods. Select delivery at checkout. Quote ₦2,000 and leave approval pending. Complete production, try dispatch, then approve. | Checkout shows a pending fee. Paid delivery defaults to approval. Work can reach Ready but cannot dispatch until agreed. Approved total ₦20,000. |
| F02 | 53, 54, 55 | On separate orders try free delivery, a paid fee already agreed externally, and switching to pickup before dispatch. | Zero needs no approval. External agreement requires explicit confirmation. Supported pickup clears an unused fee. Unsupported methods are unavailable. |
| F03 | 5, 27, 57, 58, 59 | Continue F01. Dispatch shirt 1 with test courier, phone, tracking reference and expected date. Ada confirms receipt. Try confirming again as owner. Quote an additional ₦1,000 for shirt 2, obtain approval and dispatch. Owner confirms. | First dispatch consumes ₦2,000 once. Customer sees dispatch details. First confirmation gives partial fulfillment and captures actor and time. A second confirmation cannot duplicate it. Final total ₦21,000. No logistics provider is invoked. |
| F04 | 60, 106 | Dispatch, request cancellation in transit and record failure with “No answer” while the rider holds the item. Attempt approval before and after confirmed return. On a separate failed attempt, update address and retry with another fee. | Approval is blocked until return. Prior failure, address and reason remain. A new fee requires review of prior charges and normal approval. A delivered garment cannot be cancelled. |
| F05 | 55, 56, 107 | Set delivery only. Decline ₦5,000. Try pickup and dispatch. Replace with ₦3,000 and approve. Repeat the refusal on fresh orders, choosing free delivery on one and requesting cancellation on another. | No pickup. Dispatch stays blocked while unresolved. Revised total ₦21,000, free total ₦18,000. Normal cancellation remains available. |
| F06 | 61, 62 | At pickup select a third-party collector. Try an empty name, then give a name without a phone. Confirm handover and inspect history and customer notification. | Name required, phone optional. Owner verifies permission manually. Garment, collector, actor, time and any balance are recorded. No OTP or signature. |
| F07 | 30, 31, 32, 33 | Ada requests a post-collection alteration with a photo and description. Quote paid work with a due date, check the default approval box and decline as Ada. Separately test free work and externally approved paid work. | Original handover remains. Paid work waits by default and refusal cannot start it. Free work can proceed after acceptance. Bypassing paid approval records external agreement. |
| F08 | 30, 104 | Fully pay and collect one ₦50,000 gown. Accept a ₦5,000 alteration. Record ₦2,000 then ₦3,000 **inside the alteration**. Reopen the original order and confirmation. | Alteration debt moves from ₦5,000 to ₦3,000 to zero. Original order remains fulfilled with ₦50,000 received and zero due. No extra receipt appears on the original. |

</details>

## Documents, privacy and recovery

<details>
<summary>D01–D06 · Check documents, privacy and recovery</summary>

| Case | D | Action | Expected result |
| --- | --- | --- | --- |
| D01 | 3, 50, 63 | Open an accepted order as both parties. Compare **Order confirmation and PDF**, **Print A4**, PDF and WhatsApp draft. Repeat for a walk-in and with tracking disabled. | Branding, shop contacts, customer name and phone, order number and date, garments, quantities, dates, prices, fees and totals match. Paid and outstanding appear only when enabled. Confirmation is distinct from proof of payment. Walk-in sharing has no customer login link. |
| D02 | 64, 65, 67, 68 | Select two identical garments with different wearers. Preview both production sheets, print batch labels and reprint one label. Inspect the actual PDFs and A4 preview. | Each number is unique and stable. Sheets show full wearer name, style, fabric, photos, instructions, units, due date, version and print date. Labels show business, number, wearer, style and date. Neither exposes contacts or money. Labels omit measurements. |
| D03 | 25, 66, 108 | Keep the first sheet. Change a measurement with a reason if locked. Reopen the latest sheet. Select the old version and reprint it. Search the printed number in Workshop and later Archive. | New revision is current. Old copy is marked **Superseded** with its original values. History identifies the actor, change and time. Original number retrieves current details. |
| D04 | 3, 108 | Accept two gowns, discount ₦10,000, cancel one, record ₦45,000 and reschedule the other. Record the confirmation revision numbers. Switch tracking off, reload both views, then restore. | With only those edits, payment is V4 and reschedule V5. Hiding V4 leaves V5 unchanged. No private payment details remain visible. Restoring tracking brings back the same V4 and V5. |
| D05 | 75, 108 | Run the automated orders journey below. It simulates a failed unit lookup, retries, selects a superseded sheet, forces a failed refresh and retries again. | No sheet can print with unverified units. No stale preview appears during failure. Retry preserves the chosen historical revision instead of silently printing the current one. |
| D06 | 6, 48, 66, 71, 108 | Copy Ada’s test order, document and inbox links. Try them as guest, second customer and owner B. Try an owner-only sheet as Ada. Search Shop A’s garment in Shop B. | Sign-in, access denial or no result. No other customer’s history, profile, photo, debt or notification is exposed. Ada sees her own confirmation only. |

</details>

## Notifications and reporting

<details>
<summary>N01–N03 and R01–R03 · Check messages and reports</summary>

| Case | D | Action | Expected result |
| --- | --- | --- | --- |
| N01 | 45, 46, 47, 48 | Keep both inboxes open while submitting, accepting, declining, scheduling, requesting cancellation, completing fittings and handing over. Mark two garments Ready together. Open a link, mark one read and then all. Reload. | Live unread counts and recipient-specific links agree with history. Missing measurements and decisions reach the right person. One batch Ready message lists both pieces. Routine stages stay in the timeline. Read state persists. |
| N02 | 12, 49 | In Mailpit filter by each run email. Inspect new order, quote, reply, cancellation and acceptance messages. Check the shop host, order link and preference link. Disable Ada’s email updates and trigger another event. Make a manual payment and correction in isolation. | Relevant recipients only. Opt-out suppresses optional mail while in-app updates continue. Neither payment action sends a notification. Mailpit proves local capture only. |
| N03 | 50, 51, 52 | Inspect **Call** and WhatsApp links for online and walk-in records with test phone numbers. Open the draft and cancel. Inspect browser permissions. | Correct number and editable message. No automatic WhatsApp, SMS, call or browser push permission request. Record native app handoff separately on a device. |
| R01 | 13, 99, 100 | In a clean shop accept one ₦18,000 order, approve ₦2,000 delivery and leave it unpaid. Compare **Payments** and **Reports** for today, week, month, year and custom dates covering acceptance. Export PDF and Excel. | One order, ₦20,000 value, zero discount, ₦2,000 delivery, zero received, ₦20,000 outstanding and one debtor. Verify labels, dates and figures in both files. No unrelated accounting or inventory figures. |
| R02 | 3, 13, 100 | Add a second unpaid order for the same customer. Compare debtor count with links. Open reports, disable tracking in another tab and export from the first tab. | Debtor count remains one. Links lead to each order. Downloads recheck visibility and omit payment rows. Re-enabling restores records. |
| R03 | 100, 105 | Use the controlled Lagos month boundary in **ReportTests**. For UI reconciliation use equivalent seeded January/February records. Accept ₦100,000 in January, record ₦40,000 in January and ₦60,000 in February. Export each month separately. | January value ₦100,000, receipts ₦40,000, closing debt ₦60,000. February value zero, receipts ₦60,000, closing debt zero. Weeks start Monday. Record the UI comparison as Blocked if dated data is unavailable. Do not change the machine clock. |

</details>

## Mobile walkthrough

<details>
<summary>M01–M05 · Repeat the quick test at 360 px and check all screen sizes</summary>

Use browser device emulation with touch enabled for narrow screens. Test **320, 360, 375, 390, 412 and 430 px**, then **768 and 1024 px**, then **1280, 1440 and 1920 px**. Record the actual width, height, browser and orientation. Repeat the smoke test at 360 px, then use the checkpoints below at each width. The automated width sweep measures overflow at selected screens. It does not judge readability or whether a control is obscured.

| Case | D | Action | Expected result |
| --- | --- | --- | --- |
| M01 | 1, 22, 40, 53 | Platform home → shop → styles → shirt → cart → sign-in → checkout. Increase quantity and enter address and date. Rotate or resize while editing. | Navigation, cart, options, address and submit control fit. No page-wide horizontal scroll or lost selections. Errors remain beside the field. |
| M02 | 18, 19, 48, 70, 82 | Customer account → wearer → fractions and units → design request → photo → quote → order → notifications. Use keyboard navigation and zoom. | Labels and validation remain readable. Controls are reachable, touch targets do not overlap, photo fits and inbox links open the intended order. |
| M03 | 26, 27, 63, 67, 99 | Backoffice → Orders → multi-garment order → **Skip to order total and actions** → preparation → Workshop → documents → pickup or dispatch → Payments → Reports. Open and cancel dialogs. | Shortcut reaches visible totals. Stage, payment and release controls remain usable. Totals, labels and long names wrap without clipping. Closing dialogs returns usable focus. |
| M04 | 77 | Open admin login and the style gallery on a test admin account. Preview a local photo, check controls and inspect the menu. Test slow loading, an empty list and a recoverable error. | Forms and previews fit, errors can be retried, and shop measurement templates are absent. The automated gallery check uses a simulated admin session. |
| M05 | 50, 51, 63, 82 | **Pre-production** on physical Android and iPhone, repeat M01–M03. Test the software keyboard, back navigation, photo chooser, native links and PDF opening. Cancel before sending or calling. | Focused inputs and submit actions stay reachable. Files open correctly and external drafts can be cancelled. Record device model and OS. Leave Not run until hardware testing occurs. |

</details>

## Upgrade and release checks

<details>
<summary>U01–U02 · Check upgrades and email before release</summary>

| Case | D | Action | Expected result |
| --- | --- | --- | --- |
| U01 | 102 | Run **PhaseThreeUpgradePreservesMeasuredCartAndOnlyRequestsOneSettingsReview** with the command below. Compare the old customer, account access, profile, price, cart and settings before and after two migration attempts. Also onboard a fresh shop. | Legacy cart keeps two shirts at ₦18,000 each, 81.28 cm chest and “Add a pocket”. Legacy provider remains undecided. Tracking on, no default deposit, pickup only, inches and three editable templates. Save clears the one-time review and repeat migration adds no duplicates. A new shop skips the legacy prompt. |
| U02 | 12, 49 | **Pre-production** only, use the approved staging provider and test recipients. Repeat N02 and exercise a controlled failed delivery and recovery. | Message reaches only the intended mailbox, links work, preferences are honoured and recovery does not duplicate messages. A manual receipt sends no notification. Leave Not run while using Mailpit only. |

</details>

## Automated regression

<details>
<summary>Run developer tests</summary>

Run from the repository root after setup, using Docker Desktop, the trusted local HTTPS certificate and installed Microsoft Edge. These commands are for local test systems. Browser tests create temporary shops and use the local Compose database for cleanup. Confirm `E2E_BASE_URL` is unset or points to that local stack. Never direct this suite at production.

### Backend and frontend

```powershell
dotnet restore TailorSpadi.sln --locked-mode
dotnet build TailorSpadi.sln --no-restore
dotnet test tests/TailorSpadi.UnitTests --no-build
$phase3 = 'CartJourneyTests','CommerceApiTests','CustomWorkTests','WorkshopTests','PaymentTests','FulfillmentTests','NotificationTests','MigrationTests'
$filter = ($phase3 | ForEach-Object { "FullyQualifiedName~$_" }) -join '|'
dotnet test tests/TailorSpadi.IntegrationTests --no-build --filter $filter --logger trx --results-directory artifacts/phase3-tests
npm.cmd run build
npm.cmd test
```

For a focused upgrade and reminder retest, run the following after the build. The upgrade fixture uses a disposable PostgreSQL database. Do not downgrade a shared or live shop.

```powershell
dotnet test tests/TailorSpadi.IntegrationTests --no-build --filter "FullyQualifiedName~PhaseThreeUpgrade|FullyQualifiedName~RemindersSeparateLocalDates"
```

### Browser, responsive layout and Mailpit

```powershell
$env:E2E_MAILPIT = '1'
$env:E2E_RESPONSIVE = '1'
try {
    npm.cmd run test:e2e -- "browser/(orders|custom-work|platform-landing|style-gallery)\.spec\.ts" --timeout=900000
} finally {
    Remove-Item Env:E2E_MAILPIT, Env:E2E_RESPONSIVE -ErrorAction SilentlyContinue
}
```

Inspect failures in `artifacts/playwright` and the PDF, spreadsheet and screenshot outputs under `artifacts`. Save copies before rerunning. If the gateway returns 502, check readiness and container logs. If an action times out, check order history and the inbox before repeating a submission. Record the first failure and the retest separately. A passing automated test only covers its assertions.

</details>

## Record results and sign off

<details>
<summary>Review results and decide whether to release</summary>

1. Enter the build identifier, tester, date, shop hosts and environment in the tracker. Use **Pass**, **Fail**, **Blocked** or **Not run**. A case passes only when each expected result is observed. If a branch cannot be exercised, record the missing branch and mark the case Blocked. Keep pre-production checks open until executed.
2. For every failure include case ID, decision number, role, URL path, browser and width, order or garment number, steps, actual result, expected result and defect reference. Attach redacted evidence. Never include credentials, access tokens, reset links or real customer data.
3. Retest on the corrected build. Preserve the original observation. Repeat related cases in both roles, especially after a change to payments, permissions, cancellation or printing. Any unauthorized access, lost records, incorrect balance, duplicate transaction or release bypass warrants a release hold.
4. Restore pickup only, tracking on, no default deposit, original units and email preferences for the test shop. Close external drafts. Preserve evidence in a private location. Leave other users’ test data and inbox messages untouched.
5. Record the decision, reviewer, date, accepted risks and remaining work. Distinguish local acceptance from production approval. Review all related cases for each decision, including the mobile and pre-production rows. A decision appearing in the workbook does not prove it passed.

</details>
