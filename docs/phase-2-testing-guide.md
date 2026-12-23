# Phase 2 testing guide

Use this guide to verify the journey from an empty tailor shop to a customer reviewing a measured cart. Phase 2 ends at **Review your garments**. Order submission and production tracking begin in Module 6. [Project master plan](TailorSpadi_Master_Plan.md)

## Prepare the environment

1. Follow the [Windows local setup](../README.md#local-setup-windows--powershell), including HTTPS setup and the database migration. Open `https://tailorspadi.localhost:8443/health/ready` and confirm it returns HTTP 200. The default local image store is sufficient.
2. Register two test tailors and complete onboarding. Call their businesses **Shop A** and **Shop B**. Give A a distinctive palette, logo and WhatsApp number. Keep the default deep green (`#164A41`) and gold (`#C9A227`) for B. Record the two assigned HTTPS shop addresses.
3. Use separate browser profiles for the tailor and shopper so owner permissions cannot affect public checks. Keep a third, fresh profile for the second-device test. Use fictional customer details and two visibly different clothing photos.
4. On A's host, sign in at `/login` as its owner. Open the same host in the shopper profile as a guest. All paths below are relative to the shop being tested.

## Module 3 — Verify the storefront before adding stock

| ID | Action | Expected result |
| --- | --- | --- |
| 3.1 | Open each shop homepage as a guest. | Each shows its own business name and branding. A shows its custom palette and logo. B uses the default colors. |
| 3.2 | Open A before publishing any styles. Select **Contact the tailor**. | The homepage shows **Our collection is coming soon**. The contact action opens A's WhatsApp contact. |

## Module 4 — Create, preview and publish a style

Run these steps in order. Keep the shopper window open to check what is public.

| ID | Action | Expected result |
| --- | --- | --- |
| 4.1 | In A's `/backoffice/styles`, create **Linen Senator**, save an incomplete draft, leave the editor and reopen it. Try to publish it. | The saved fields return. Publishing identifies missing required information. The shopper still sees an empty shop. |
| 4.2 | Set the price to 18,000, production time to seven days and required measurement to **Chest**. Upload two photos, choose the cover by moving it first, adjust its crop and wait for **Saved**. Open **Preview**. | The card uses the cover crop. The detail preview lets you switch photos and shows the price, production time and measurement reminder. A guest cannot open the private preview photo URL. |
| 4.3 | Publish the shirt. Browse to it from A’s homepage, view both photos and use **Share style** or its copy-link fallback. Open the link in another browser. | Both browsers show A’s published shirt. Its photos load from A’s TailorSpadi host. With only this style published, the homepage gallery can cycle through its photos. |
| 4.4 | Change the price in the editor and wait for autosave. Filter the backoffice list by **Published with pending edits**. Review the changes, then discard them. | The style appears under the filter. The review identifies the old and proposed prices. The shopper sees 18,000 throughout. Discard restores that price in the editor and the status returns to **Published**. |
| 4.5 | Publish **Linen Tunic** with a photo and no required measurements. Feature both styles, change their positions and reload the homepage. Clear the featured positions. Search and filter the catalog, open a style and go back. | The header identifies A. The gallery follows featured order, then uses recent styles when positions are cleared. **Shop collection** includes both styles in publication order, newest first. The tunic can be added without measurements. Back restores search and filters. **Clear filters** is available for a filtered search with no matches. |
| 4.6 | In Shop B, create a style with the same name as A's shirt. Check both catalogs. Attempt to open A's style editor under B's host using A's style ID. | B can manage its own style independently. B cannot read or edit A's draft. Publishing in one shop leaves the other shop's listing intact. |

## Module 5 — Prepare and review a customer cart

Keep **Linen Senator** published in A at 18,000 and available to order until step 5.6.

| ID | Action | Expected result |
| --- | --- | --- |
| 5.1 | As a guest on A, add the shirt twice. Open the cart, then close and reopen the browser in the same profile. Visit B's cart. | A retains two shirts, the header count is two and the total is 36,000. B starts with an empty cart. |
| 5.2 | From A's cart, select **Sign in to add measurements** and create a customer account. Refresh the cart. | Registration returns the shopper to their item. The style and quantity two survive the guest-cart merge. Refreshing does not double the quantity. |
| 5.3 | Select **Customize one**. Add the instruction **Add a chest pocket** to one shirt. Create a measurement profile with a 32-inch chest, then switch the input unit to centimetres. Save and select the profile. | The two shirts can be edited independently. The total stays 36,000. The chest converts to 81.28 cm and the note belongs to the selected shirt. |
| 5.4 | Add the required measurements to the other shirt. Use **Add another like this**, remove the new line, then use **Undo**. Remove that extra line again. Continue to garment review. | The copied line starts with blank instructions. Undo restores it and its quantity. Final review shows two shirts, A as the receiving tailor, each shirt's required measurements with units, and the pocket instruction only on the intended shirt. |
| 5.5 | Sign in to Shop A as the same customer in the fresh browser profile and reopen the cart. Save an address in the customer account and revisit it. As A's tailor, create a fictional walk-in customer and check B's customer list. | The second browser shows the same saved cart. The customer's address persists. The walk-in record is visible to A and private from B. |
| 5.6 | Publish a shirt price of 20,000. Refresh the cart and accept the change on both lines. Clear **Available to order**, publish, then revisit the saved style link and cart. | The cart shows the old and new prices. After acceptance the two shirts total 40,000. Once unavailable, the published shirt remains visible, **Add to cart** is disabled and its cart lines are excluded from the available total. |
| 5.7 | Add an available tunic, unpublish the shirt and reopen its previously public style and photo URLs. Revisit the cart. Then unpublish the tunic too. | The shirt page shows **Style unavailable** and its photo is inaccessible. Only the tunic contributes to the available total. Once both styles are unavailable, the shopper cannot continue to review. |

## Mobile and desktop pass

Repeat the browse, select, add-to-cart and review journey at **390 px** and **1280 px** viewport widths while the styles are published. On mobile, check that two catalog cards fit per row, long names wrap, photo controls are tappable and the cart actions remain reachable without horizontal scrolling. On desktop, check that both photos and measurement fields are readable. Compare the shop identity on the homepage, style detail and backoffice screens.

## Automated verification

Run from the repository root after local setup. Keep Docker Desktop running for the PostgreSQL integration tests. The browser journey requires the running HTTPS gateway and installed Microsoft Edge.

```powershell
dotnet build TailorSpadi.sln --no-restore
dotnet test TailorSpadi.sln --no-build
npm test
npm run test:e2e -- tests/browser/phase-two.spec.ts
```

The [browser journey](../tests/browser/phase-two.spec.ts) verifies publication, mobile shopping, guest registration and cart review on a second device. The [catalog tests](../tests/TailorSpadi.IntegrationTests/CatalogApiTests.cs) and [commerce tests](../tests/TailorSpadi.IntegrationTests/CommerceApiTests.cs) exercise the API rules independently. The [Cloudinary tests](../tests/TailorSpadi.IntegrationTests/CloudinaryFileStorageTests.cs) simulate provider responses. To verify a configured Cloudinary staging account, repeat steps 4.2, 4.3 and 5.7 there with a newly uploaded image.

## Record the result

Record the commit, date, browser, viewport and storage provider used. Mark each case **Pass**, **Fail** or **Blocked**. For a failure, include the case ID, shop, user role, steps, expected result and observed result. Attach a screenshot or failing test name. Record the automated suite results separately so it is clear which checks were performed manually.

### Local verification on 19 December 2026

Application revision `2d74d71`, with the updated browser assertions in this change. The local HTTPS gateway used the Local image storage provider.

| Automated check | Result |
| --- | --- |
| Phase 2 browser journey (Microsoft Edge) | Passed. The tailor previewed and published a measured shirt. The 390 × 844 mobile storefront showed the tenant identity, gallery and both published styles. The shopper registered with a guest cart, saved a measurement and garment instructions, and reopened the same review at 1366 × 900 in a separate browser context. |
| Catalog and commerce API suites (PostgreSQL 17) | All 8 passed. Coverage included draft and photo privacy, publication, featured ordering, tenant isolation, guest-cart merge retries, price changes, unpublished items, customer profiles and walk-in records. |

To repeat the targeted API run, use `dotnet test tests/TailorSpadi.IntegrationTests --no-restore --filter "FullyQualifiedName~CatalogApiTests|FullyQualifiedName~CommerceApiTests"`.

The manual cases above and the live Cloudinary staging check were outside this automated run.
