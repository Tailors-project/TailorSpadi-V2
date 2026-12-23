# TailorSpadi UI review

The storefront helps shoppers compare garments and visit a tailor’s shop. Business and administration screens prioritize completing tasks and finding the next action. The redesign keeps existing photography, tenant colors, links and form flows.

| Area | Issue | Change |
| --- | --- | --- |
| Discovery | The headline split at hyphens and the featured portrait had wide blank margins. | Grouped the tailoring phrase in italic type and added selectable side previews when at least three styles are available. The main portrait stays uncropped. |
| Gallery controls | The controls were hard to distinguish from the caption. | Outlined the buttons, stacked the caption on narrow screens and added keyboard focus indicators over images. |
| Shop catalog | Long filter values could widen grid columns. Photo buttons were 40px wide. | Allowed filter columns to shrink and rows to wrap. Enlarged photo buttons and filter targets. |
| Account forms | Faint field borders and small buttons weakened the main action. Recovery and registration links wrapped mid-label. | Increased field contrast and height, widened submit actions and spaced the business sign-in links independently. |
| Business workspace | Active navigation relied on color and lost its background on hover. | Added an inset marker and retained the selected state on hover. |
| Workspace home | The upload control dominated the page and categories were only accessible from the sidebar. | Grouped owner shortcuts above a dedicated logo section that explains when the file is applied. |
| Customer account | Saved addresses competed with action buttons, which wrapped onto separate lines. | Stacked labels and details, paired Edit and Remove, and named each action for screen readers. |
| Onboarding | Wrapping changed as the active step changed. | Aligned steps in a responsive grid with a persistent indicator for the current step. |
| Administration | Management links looked like body text. Gallery and category controls had uneven spacing. | Made each management link a full-width row and aligned heading, field and button spacing. |
| Admin editors | Selecting a published style on mobile left its editor above the viewport. | Moved focus to the name field, restored focus on Cancel and included the item name in action labels. |

## Browser coverage

Checked 320, 360, 768 and 1280 CSS pixels using Chrome and the local production bundles. The checks used existing accounts without submitting changes.

- Public pages included discovery, registration, sign-in, password recovery and reset forms.
- Customer pages included the shop home, catalog, product details, cart, review, account, measurement editor and address editor.
- Business pages included the business list, workspace, style catalog, new style page, style editor, categories, customer list, member details and walk-in form.
- Live administration checks covered sign-in, dashboard, category list, new and edit category forms, gallery upload form and published style editor. On mobile, selecting the last item in each list brought the name field into view. Cancel returned focus to the same item.
- The existing owner redirected to the business list during onboarding. Sample data supplied all four onboarding steps in an isolated browser session.

## Regression checks

Use the landing page browser tests for playback, reduced motion, preview selection and feed refresh. Check sign-in at 320, 360, 768 and 1280 CSS pixels. Tab through both forms and verify that validation messages stay beside their fields.

With authenticated test data, check long category names, gallery editing, tenant navigation and catalog filters. Verify both light and dark tenant palettes and confirm the selected navigation item stays identifiable on hover.
