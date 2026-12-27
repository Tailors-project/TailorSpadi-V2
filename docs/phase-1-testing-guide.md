# Phase 1 testing guide

Check that the platform starts, owners can launch a shop and customers can sign in safely.

1. Save a copy of the [Phase 1 tracker](phase-1-test-tracker.xlsx). Fill in **Run**, then use **Cases** in order. Choose **Pass** when every check matches, **Fail** for a mismatch or **Blocked** if you cannot test. Leave untried rows as **Not run**.
2. Use the [local setup](../README.md#local-setup-windows--powershell) and [test inbox](http://127.0.0.1:8025) with the Mailpit override described in the README. Use fictional accounts only.
3. Open the [platform](https://tailorspadi.localhost:8443/) in two separate browser profiles for owners A and B. Use a third profile for the customer. Keep two small test logos and an invalid image handy.
4. For failures, record the shop, browser, steps and observed result. Hide passwords, cookies and reset links in screenshots. Record fixes in **Retest**.

## Start here

| ID | What to do | What to check |
| --- | --- | --- |
| F01 | On a fresh test environment, follow the README to build, migrate and start the stack. | The build and migrations finish successfully. The HTTPS homepage opens without a certificate warning. |
| F02 | On the platform, open /health/live and /health/ready. | Both return HTTP 200 without exposing private configuration. |
| M01 | Open /register, /login and /admin/login. Try /onboarding signed out and visit an unknown shop address. | Each form loads. Onboarding requires login. An unknown shop returns 404. |
| M02 | Try invalid details at /register. Register owner A, sign out and repeat with the same email in different case. | Only the first valid registration creates an account. Invalid and duplicate entries show errors. |
| M03 | Try a wrong password and an unknown email. Sign in correctly, refresh, open another tab, then sign out and revisit onboarding. | Both failures show the same error. Sign-in survives refresh. Sign-out protects onboarding again. |
| M04 | Sign in again. Try blank business details, then save John & Sons Fashion and reload. Register B separately. | Missing details block progress. A sees the saved draft. B starts with a blank draft. |
| M05 | Choose colours and a valid logo. Try SVG, fake and oversized images over 2 MiB. Save valid branding and reload. | Invalid files are rejected. The saved logo and colours return. |
| M06 | Check the suggested address. Try a reserved name, then save an available name. Reach Review and refresh. | John & Sons Fashion gives john-and-sons-fashion. The address is read-only. Reserved names block progress. Review resumes. |
| M07 | Select **Launch my business**. Save the website and backoffice links. Open both and sign in as A at the shop. | The branded shop opens and A can enter its backoffice. |
| M08 | Revisit /businesses and /onboarding as A. Launch B with a different name. Try A’s owner login at B. | A has one shop and cannot launch another. A cannot enter B’s workspace. |
| M09 | In A’s backoffice use **Replace logo**. Reload the public shop, then try an invalid replacement. | The new logo appears publicly and survives the failed replacement. |
| M10 | On A, try invalid details at /register-customer, then register. Sign out and use /customer/login. Open /customer and /backoffice. | Only valid details work. The customer can open their account and cannot enter the backoffice. |
| M11 | On B, try a wrong password, then sign in as the same customer. Choose **Join this store**. Revisit both shops. | Only valid login permits joining. Both shops accept the customer without granting staff access. |
| M12 | On the platform try /forgot-password with known and unknown emails. Try an invalid reset link, then use the valid test email to reset the password. | Both requests show the same response. Invalid links fail. Only the new password works after reset. |
| M13 | Try /admin signed out. At /admin/login try an owner, a customer and a provisioned test admin. | Only the test admin can enter. Mark Blocked if no test admin is available. |
| M14 | Inspect platform and shop cookies and browser storage using the Module 2 guide. Sign out of the shop. | Secure, HttpOnly, host-only Strict cookies stay separate. No tokens in web storage. Shop sign-out clears its refresh cookie. |
| M15 | With a fresh owner at 390 px, navigate forms by keyboard. Go offline while saving a draft. Reconnect, retry and reload. | Focus and errors stay visible. Controls fit. The retry saves the draft and it survives reload. |

## Developer checks

Use the [Module 2 guide](module-2-testing-guide.md) for detailed steps, API checks and regression commands. Record each test group below separately using its latest test output. Leave groups without evidence untested.

| ID | What to do | What to check |
| --- | --- | --- |
| `IdentityApiTests` | Register normalized/duplicate emails; sign in; rotate and reuse cookies; logout; reset/change passwords; omit CSRF header or change Origin | Correct validation; generic credential errors; revocation enforced; bad CSRF rejected; four simultaneous refreshes yield one success and three unauthorized responses |
| `IdentityExpiryTests` | Advance the injected clock past reset-token, refresh-token and lockout durations | Reset expires after 30 minutes; refresh after 14 days; temporary lockout ends after its configured period |
| `OnboardingApiTests` | Save/reload drafts; submit incomplete completion; complete repeatedly and concurrently; allocate identical business names | No incomplete activation, duplicate tenant or duplicate subdomain; idempotent completion |
| `ModuleTwoCompletionTests` | Replay concurrent refreshes; change security stamp; save review; change tenant status as admin/non-admin; attempt invalid relationships and cross-tenant writes | Family revocation, saved review, correct cache invalidation, admin-only status changes and database/write guards enforced |
| `TenantIsolationTests` | Use tenant A identity/data against B | Cross-tenant access rejected; query/write isolation holds |
| `TenantResolutionTests` | Resolve known, unknown and inactive hosts; exercise malformed/untrusted hosts and cache behavior | Host alone determines tenant; unknown/incomplete is 404, suspended/deactivated is 403; no forwarded-host bypass |
| `AdminSeparationTests` | Mix admin, platform and tenant accounts/audiences | No cross-scope privilege escalation; guarded admin provisioning |
| `LogoUploadTests` | Send valid/invalid formats, oversized/invalid images and unauthorized uploads | Only valid authorized images saved; safe public delivery |
| `LocalFileStorageTests` | Cancel storage writes | Temporary files cleaned up |
| `MigrationTests` | Apply migrations to an empty database and compare EF model | Migration succeeds; no pending model changes |
| `RateLimitTests` | Exceed configured test login request limit | 429 with Retry-After |
| `PostgresTests` | Connect to real PostgreSQL and round-trip dates | Readiness succeeds; UTC instants and calendar dates are preserved |
| `ApiTests` | Request public metadata and health endpoints with unavailable database | Liveness/system-info remain independent of database availability; readiness reports failure correctly |
