# Phase 4 gap-closure tests

Save a copy of the [Phase 4 Excel tracker](phase-4-test-tracker.xlsx) for each QA run. Use the same two tabs as Phase 2.

1. Fill in the yellow fields on **Run**.
2. Open **Cases** and start with **T01**. Select the first result and record any defect in **What happened / defect**.
3. After a fix, enter **Retest** and the build number. **Run** updates the totals automatically.

For extra detail, right-click a sheet tab and choose **Unhide**. **Decisions** maps all 121 decisions and 15 clarifications to cases. **Widths** records the screen sizes for M01–M04.

The workbook covers the full phase. The tables below focus on the six gaps identified during acceptance.

Use a disposable test environment. Use separate browsers or private sessions for Super Admin, the business owner, an employee, a learner and a customer. Use Mailpit for email. Record the build, role, viewport, result and any failing step. Repeat the customer and business screens at 360 px and desktop width. Check that controls fit, keyboard focus is visible and the page does not scroll sideways.

## Before activating commercial plans

| Check | Steps | Pass if |
| --- | --- | --- |
| Name (C1) | Issue a receipt. Change the employee’s name in Personal profile. Refresh Staff and open the receipt. | Current name changes, receipt stays unchanged, owner receives a notice and the audit contains both names. |
| Email (C2) | Sign in on two browsers. Try a duplicate email and a wrong password. Enter a new address with the right password. Try a wrong code, then use the code from Mailpit. | Invalid changes fail. The old address works until verification. Both sessions end. Only the new address signs in. The old inbox and owner receive notices. Staff number, access and history remain intact. |
| Private photo (C3, C5, C6) | Upload a large portrait, then replace and remove it. Try an invalid file and an oversized image. Repeat from a customer account. | Valid photos preview before saving, retain proportions and fit 512 × 512. Invalid files show a reason. The employer cannot edit the private photo. Business usage stays unchanged. |
| Invitation (C4, C5) | Join with a personal photo, a different upload and no photo using separate invitations. Change each photo after joining. End one membership. | Copy is hidden without a personal photo. Skip works at quota. Changing either picture leaves the other intact. The old staff record retains its picture. |
| Usage (C7) | Upload, replace and remove a catalogue image. Accept a quote with a photo. Compare the business and admin usage before and after verification. | Only stored bytes count. A copied quote photo is counted once. Corrections appear in the audit. |
| Missing file (C8) | In a test fixture, temporarily make a referenced image unavailable. As Super Admin run Verify storage twice. Restore access and retry. | A single unresolved issue appears. The record and size survive. Shoppers see a placeholder. Retry clears the warning and records resolution. Check the daily run too. |
| Region (C9, C10) | Compare a 23:30 UTC transaction in UTC and Africa/Lagos. Cancel a zone change, then confirm one. Check dashboard, report, receipt, notifications and subscription. | Lagos shows the next day. UTC timestamps and date-only fields remain unchanged. Audit records confirmed changes. Nigeria and NGN are fixed. 15000 displays as ₦15,000.00. |

## After activation on the isolated fixture

Use a new Free business. Configure Starter pricing and a receiving account. Keep at least one higher plan unpriced.

| Check | Steps | Pass if |
| --- | --- | --- |
| Locked access (C11) | Select Reports as the owner. Choose Maybe later. Check the same menu as an employee and learner. | Owner sees the lock, benefit, minimum plan and price. Dismissal keeps the screen. Excluded actions are hidden for staff. Historical records remain available after downgrade. |
| Upgrade (C12) | Choose Upgrade plan. Compare plans, return, then try an eligible trial. Submit a test transfer and approve it manually as an authorized admin. | The qualifying plan is highlighted. The current plan and applicable cost are clear. The trial requires no payment. A pending transfer never grants paid access. |
| Warnings (C13, C14) | Use a limit of 10. Reach 8, 9 and 10. Repeat at the same level. Reduce to 8 and then 7. Repeat with a limit of 1 and with unlimited usage. | One owner notice per threshold, email only at 100%. Persistent limits rearm below 75%. A jump to 100% sends only that warning. Unlimited usage produces none. |
| Reset (C14) | Cross local midnight on the first day of the month. Upgrade to a larger limit. | Orders and first quotes reset. Storage, people and published styles remain. Warnings follow the new allowance. No records are removed. |
| Missing price (C15) | Select a locked feature whose minimum plan has no price. Open Contact Support. Repeat without an active bank account. | The UI shows Pricing currently unavailable, priced alternatives and an eligible trial where available. Support includes the feature and plan. Invalid payment submissions are unavailable. |

Keep real customer information, bank details, passwords and verification codes out of QA evidence.
