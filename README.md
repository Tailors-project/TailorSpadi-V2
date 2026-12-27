# TailorSpadi

TailorSpadi gives each tailoring business a storefront and a private backoffice.
Owners can onboard a business, manage draft and published styles, and keep walk-in
customer records. Shoppers can browse styles, save measurements and addresses, and
submit a shop-specific order for review. Owners can accept, decline or record walk-in
orders. Shops can manage wearer profiles and measurement templates, then record
measurements and fabric receipt for each accepted garment. Customers can also
request private designs, review quotes and manage changes under **My orders**.
The app uses a .NET 10 API, PostgreSQL 17 and three React applications.

## Try the catalog, cart and orders

New shops start with TailorSpadi’s deep green (`#164A41`) and gold (`#C9A227`).
A tailor can choose different colors during onboarding. The storefront and
backoffice use the palette saved for the business at the current shop address.

1. Complete business onboarding, sign in on the assigned tenant host, and open
   `/backoffice/styles`. Create a style, add a photo, price, production time and any
   required measurements, preview it, then publish it.
2. On the tenant storefront, open `/styles`, choose an available style and add
   it to the cart. On a phone the catalog displays two styles per row.
3. Open `/cart`, sign in to select or create a measurement profile, and continue
   to garment review. The server calculates the total from published prices,
   flags unavailable selections and keeps each shop's cart separate.

4. On `/cart/review`, optionally choose a preferred completion date and select
   **Place order**. Missing measurements can follow later. Unavailable or
   unconfirmed price changes stay in the cart. No payment is collected.
5. In a separate owner session open `/backoffice/orders`. Review the order, set
   the dates for each garment or apply one date to all, then accept. To decline,
   enter a reason visible to the customer. Reopen **My orders** in the customer
   account to see the decision.
6. For an in-person order, save a walk-in under **Customers**, then select
   **New order** from their record. Enter a name, agreed price and completion
   date per garment. Saving accepts the order immediately.
7. Open **Workshop** in the backoffice. Choose a reminder group or search
   by customer, phone, wearer or garment number. Select an order, choose
   garments and update their stage. Confirm fabric receipt when prompted.
   Each selection shows its own result. A blocked garment stays in place.
8. Mark ready garments **Collected or delivered** only after handover.
   Customers can then request alterations from **My orders**. Review the
   request in the workshop. Paid online work defaults to customer approval.
   Alteration charges stay separate from the original order.
9. Open **Print documents and labels** on an accepted order. Select a
   confirmation, production sheets or garment labels. Select one garment to
   print a replacement label. Choose **Print A4** or **Download PDF**.
   Version history opens older copies marked **Superseded**. To check current
   details, enter the garment number from any label or sheet in **Workshop**.
   For completed work, select **Archive** before searching.
10. Customers can open **Order confirmation and PDF** under **My orders**.
    WhatsApp sharing opens a draft for manual sending. For walk-ins, attach
    the downloaded PDF directly. The confirmation is separate from a receipt.

Apply migrations through `NotificationMembership` with the database update command below before
starting the updated API. Existing shops start with tracking enabled and no
default deposit. Existing orders have no receipts until a tailor records them.

## Arrange pickup and delivery

Open **Orders → Pickup and delivery settings**. New and upgraded shops start with
pickup only. Choose delivery only or both methods to collect addresses at checkout.
An order keeps its delivery address when the customer's saved address changes.

- Review the address and enter a fee, including zero for free delivery. Customers
  can approve or decline a paid fee. Only mark it agreed externally if you have
  already discussed it. Production can continue while approval is pending.
- Select the ready garments to dispatch or collect. Acknowledge the balance if
  money is owed. For someone collecting on a customer's behalf, verify permission
  and enter the collector's name.
- Either party can confirm delivery. Record the reason if it fails. Confirm
  return before cancelling or sending the same garments again. Review the
  previous charge before adding a new one.

## Check notifications and reports

Open **Notifications** to review updates, follow an order link, mark messages
read or turn off optional email. Calls and WhatsApp messages are manual.
Payment entries never trigger customer alerts.

Open **Reports** in the shop workspace. Select a preset or a custom range
and download the summary as PDF or Excel. Weeks start Monday. Dates follow
Lagos time. Order value follows acceptance, payments follow receipt and balances
show what remained due at the close of the selected period. Turning payment
tracking off hides those payment figures in both the page and downloads.

## Record payments

- Open **Payments** in the backoffice to see receipts today and this month,
  total outstanding and the number of customers owing. Links lead to customer
  records and individual orders, including completed orders with balances.
- On an accepted order, choose **Record payment**, enter money already received
  and save. **Pay full balance** fills the amount. Method and private notes are
  optional. The app does not collect funds or send payment notifications.
- Open **Payment history** and choose **Correct payment** to fix a mistake.
  Give a reason and confirm. An incorrect duplicate can be corrected to zero.
  The original, reversal and replacement stay together in history. Handle
  refunds and any excess after cancellation directly with the customer.
- A paid alteration has its own payment form. The original order amount and
  receipts stay separate. Outstanding amounts do not stop production. At
  handover, review the remaining order balance and confirm before release.
- **Payment tracking** on the Payments page controls visibility for the shop.
  Turning tracking off preserves the records. A default deposit percentage
  applies to newly accepted orders. Use **Request deposit** or **Change deposit**
  on an active order to set a different amount or remove the request.

## Local setup (Windows / PowerShell)

Requires .NET SDK 10.0.201+, Node 22.12+, Docker Desktop's Linux engine and
OpenSSL (included with Git for Windows). Run from the repository root:

```powershell
./scripts/Initialize-Local.ps1
./scripts/Initialize-LocalTls.ps1 -Trust
docker compose up -d postgres
dotnet restore TailorSpadi.sln --locked-mode
dotnet tool restore
npm ci
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update --project src/Backend/TailorSpadi.Infrastructure --startup-project src/Backend/TailorSpadi.Api
docker compose up --build -d --wait
```

If Windows marks a copied script as downloaded, review it and use a process-only
execution policy override: `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Initialize-Local.ps1`.
Do not change the machine-wide execution policy.

The initialization script preserves the existing database password, adds a signing
key when upgrading Module 1, and configures .NET user secrets without printing
credentials. `.env`, private certificates, uploaded files and build output are ignored.

The TLS script generates a 90-day certificate for localhost, tailorspadi.localhost, *.tailorspadi.localhost and
127.0.0.1. `-Trust` installs this certificate in the current Windows user's trusted
root store. It is for this local environment only. Keep its private key private.
To renew, pass `-Renew -Trust` to the TLS
script, and restart the gateway. Remove the old certificate from the user's trusted
root store when it is no longer needed.

| Page/service | Address |
| --- | --- |
| Storefront | https://tailorspadi.localhost:8443 |
| Tailor registration | https://tailorspadi.localhost:8443/register |
| Platform sign-in / businesses | https://tailorspadi.localhost:8443/login /businesses |
| Onboarding | https://tailorspadi.localhost:8443/onboarding |
| Admin sign-in | https://tailorspadi.localhost:8443/admin/login |
| Created business | https://<assigned-subdomain>.tailorspadi.localhost:8443 |
| Business sign-in/workspace | Tenant host /login and /backoffice |
| Customer registration/sign-in | Tenant host /register-customer and /customer/login |
| Health | https://tailorspadi.localhost:8443/health/live and /health/ready |
| Public API metadata | https://tailorspadi.localhost:8443/api/system-info |

No demo tenants or default administrator credentials are seeded. Register and
complete onboarding to create a business. Unknown tenant hosts return 404;
suspended/deactivated tenants return 403. Browsers normally resolve *.tailorspadi.localhost to
loopback. Add explicit hosts entries for your created business if your OS does not.
HTTP port 8080 redirects accepted hosts to HTTPS; authentication verification uses HTTPS.

PostgreSQL is loopback-only. Its default port is 54329; change `POSTGRES_PORT` in
`.env` and rerun initialization if Windows reserves that port. This machine uses
55432. Check `netsh interface ipv4 show excludedportrange protocol=tcp` if Docker
reports a forbidden socket bind. Never delete the database volume to fix a port issue.

## Development and architecture

`TailorSpadi.sln` contains Api, Application, Domain, Infrastructure and two test
projects. Domain has no framework dependency. Application contains feature handlers,
validators and persistence contracts. Infrastructure implements those contracts with
EF Core, PostgreSQL, password hashing, token generation and local image storage.
API endpoints bind requests and dispatch through the scoped Mediator pipeline.

The React apps are npm workspaces. `tailorspadi-shared` contains the shared API client,
in-memory session store, refresh queue, route guards and form helpers. React Hook
Form handles forms; TanStack Query handles server state. The shared package's source
is compiled by each application.

For API debugging, stop the Docker API before running
`dotnet run --project src/Backend/TailorSpadi.Api`. Swagger is available at
http://localhost:5080/swagger in Development only. `npm run dev:storefront`,
`npm run dev:backoffice` and `npm run dev:admin` start Vite on 5173/5174/5175.
Run both storefront and backoffice for the landing page's business links: port 5173
redirects `/login`, `/register` and other business routes to port 5174, preserving
the hostname and query string. Business pages can also be opened directly at
http://127.0.0.1:5174/login and http://127.0.0.1:5174/register.
These HTTP servers are useful for isolated UI work; use the HTTPS Docker gateway
for host-scoped cookie and end-to-end authentication verification.

## Sessions, onboarding and storage

Access tokens last 15 minutes and stay in React memory. Refresh tokens are hashed
in PostgreSQL and rotate in host-only HttpOnly, Secure, SameSite=Strict cookies.
Platform, tenant and admin sessions have separate audiences and cookie names.
Refresh/logout require an exact accepted Origin and `X-Requested-With: TailorSpadi`.
Password/security-version changes invalidate old sessions. Reusing a rotated token
revokes its refresh-token family, including a simultaneous rotation conflict.

Each tailor can create one business and resume its unfinished draft. Business information, branding and the selected slug/review step are saved.
Completion atomically allocates the unique subdomain, activates the tenant, creates
its owner membership and records an audit entry. Repeated completion returns the
same result. Assigned subdomains cannot be renamed.

Opening a tenant's backoffice requires signing in again on that hostname. Tokens
are never transferred through URLs or browser storage. Customer accounts are global;
joining another business requires authentication. Admin receives a separate login
and a protected placeholder, not a management dashboard.

Logo uploads accept decoded PNG/JPEG/WebP within byte/pixel limits and are re-encoded
to PNG. Keys are server-generated. On Windows, both local debugging and Docker store uploads under
`%LOCALAPPDATA%/TailorSpadi/storage`. Docker mounts that directory at `/app/storage`. Failed
writes remove temporary files; failed database saves remove the new logo. Replaced
files are deleted with bounded retries, and persistent storage failures are surfaced.

## Database migrations and deployment

Apply migrations explicitly before starting the new API version. After the two
identity migrations, `PhaseTwoCatalogAndShopping` adds tenant catalogs, images,
walk-in records, customer addresses, measurement profiles and carts. Migration
tests cover an empty database, a populated Phase 1 database and model consistency.

The `NigerianLocations` migration seeds `NigerianStates` and `NigerianCities` from
`src/Backend/TailorSpadi.Infrastructure/Persistence/SeedData/nigerian-locations.json`.
The onboarding and delivery-address forms read the same directory. If either table
is empty, the next directory read seeds it again. To update a populated directory,
ship the data change in a migration as well as updating the JSON for fresh installs.

Generate a deployment script with:

```powershell
dotnet ef migrations script --idempotent --project src/Backend/TailorSpadi.Infrastructure --startup-project src/Backend/TailorSpadi.Api --output artifacts/migrations.sql
```

Back up existing data and review the script before applying it to any non-local
system. Production requires a real certificate/DNS, reviewed host configuration,
secrets, storage/backups and monitoring. This repository's Compose setup is local.

`TENANCY_BASE_DOMAIN` configures the gateway and API domain together. Replace the
local certificate for any other domain. The API accepts forwarded protocol/address
only from the configured proxy. `AUTH_SIGNING_KEY` must be a strong random secret;
startup rejects weak/missing keys and insecure production refresh-cookie settings.

For first-time platform admin access, follow [Create the first local platform admin](#create-the-first-local-platform-admin).

For local email testing, start the development stack with Mailpit.

```powershell
docker compose -f compose.yaml -f compose.mailpit.yaml up --build -d --wait
docker compose -f compose.yaml -f compose.mailpit.yaml logs -f mailpit
```

Open [the local inbox](http://127.0.0.1:8025) to inspect recipients, subjects,
links and bodies. Mailpit captures messages locally. Its SMTP port stays inside
Compose and the override clears provider credentials. Treat the inbox as private
because it can contain reset links. Use the same two Compose files for subsequent
stack updates. Production SMTP still requires STARTTLS.

Run the order journeys against this stack with optional inbox and responsive checks.

```powershell
$env:E2E_MAILPIT = '1'
$env:E2E_RESPONSIVE = '1'
npm.cmd run test:e2e -- "browser/(orders|custom-work|platform-landing|style-gallery)\.spec\.ts" --timeout=900000
Remove-Item Env:E2E_MAILPIT, Env:E2E_RESPONSIVE
```

For SMTP delivery in Compose set `SMTP_HOST`, `SMTP_FROM`, `SMTP_PORT`
(default 587), and the provider's `SMTP_USERNAME` and `SMTP_PASSWORD` in
your local environment. Use a server supporting STARTTLS. Keep credentials
out of source control. In-app updates work without SMTP.

In Development, `Email:ShowInConsole`
prints the recipient, subject and full message to the API console and, in Debug
builds, Visual Studio's Output window (select Debug). No SMTP server is needed.
This local preview includes password-reset links; do not share or collect this output.
Set `Email:ShowInConsole` to `false` to suppress message bodies. Production never
registers the development email adapter, even if this flag is set.

To enable previews in the local Docker stack:

```powershell
docker compose -f compose.yaml -f compose.email-debug.yaml up --build -d --wait
docker compose logs -f api
```

Register a test account, open `/forgot-password`, submit that email, then copy the
reset link from the API output into the browser. Unknown emails intentionally produce
no message. Links expire after 30 minutes and can be used once. Return to the normal
local configuration with `docker compose up -d --wait`; it uses Production mode.

## Create the first local platform admin

1. Complete the [local setup](#local-setup-windows--powershell) so PostgreSQL is running and the migrations are applied. Open PowerShell in the repository root.
2. Run the block below. Enter an unused email address and a strong, unique password when prompted. PowerShell hides the password as you type. If the email already belongs to a tailor or customer, the seed skips that account.

   ```powershell
   $env:Auth__AdminSeed__Email = (Read-Host 'Admin email').Trim()
   $password = Read-Host 'Admin password' -AsSecureString

   try {
       $env:Auth__AdminSeed__Password = [System.Net.NetworkCredential]::new('', $password).Password
       docker compose run --rm --no-deps `
           -e Auth__AdminSeed__Enabled=true `
           -e Auth__AdminSeed__Email `
           -e Auth__AdminSeed__Password `
           api
   }
   finally {
       Remove-Item Env:Auth__AdminSeed__Email, Env:Auth__AdminSeed__Password -ErrorAction SilentlyContinue
       $password.Dispose()
   }
   ```

3. Wait for **Platform administrator account created.**, then press **Ctrl+C** to stop the temporary API. The regular API stays running with seeding disabled. If the log says the account already exists, the seed preserved its role and password.
4. Open [local admin sign-in](https://tailorspadi.localhost:8443/admin/login), sign in with the credentials you entered, and select **Manage style gallery**.

## Verification

Save a separate copy of each phase's Excel tracker for every test run.

| Phase | Scope | Instructions | Results |
| --- | --- | --- | --- |
| 1 | Setup, sign-in and shop onboarding | [Phase 1 guide](docs/phase-1-testing-guide.md) | [Phase 1 tracker](docs/phase-1-test-tracker.xlsx) |
| 2 | Storefront, styles, measurements and cart | [Phase 2 guide](docs/phase-2-testing-guide.md) | [Phase 2 tracker](docs/phase-2-test-tracker.xlsx) |
| 3 | Orders, manual payments, fulfilment, email and responsive testing | [Phase 3 guide](docs/phase-3-testing-guide.md) | [Phase 3 tracker](docs/phase-3-test-tracker.xlsx) |

```powershell
dotnet restore TailorSpadi.sln --locked-mode
dotnet build TailorSpadi.sln --no-restore
dotnet format TailorSpadi.sln --verify-no-changes --no-restore
dotnet test TailorSpadi.sln --no-build
npm ci
npm run build
npm test
npm audit
./scripts/Verify-Routes.ps1
./scripts/Verify-Browser.ps1
npm run test:e2e
```

Database tests use disposable PostgreSQL containers and apply the real migrations.
The Playwright journeys use installed Microsoft Edge and the trusted HTTPS gateway.
They cover onboarding, private draft preview, publication, guest shopping,
measurement selection and cross-device cart review. They create uniquely named
accounts and businesses and use Docker access for cleanup. `E2E_BASE_URL` can
override the local base URL.

See [architecture](docs/architecture.md), [API contract](docs/module-2-api.md),
[coding standards](docs/coding-standards.md), [Module 2 requirements](docs/module-2-guidelines.md)
and [verification results](docs/verification.md).
For manual acceptance steps and automated checks, use the [Module 2 testing guide](docs/module-2-testing-guide.md).

### Image storage

The local provider stores catalog photos, gallery uploads and logos in one host directory. To choose another directory, set `LOCAL_UPLOAD_ROOT` to an absolute path in `.env`, rerun `./scripts/Initialize-Local.ps1` and recreate the API container. On hosts without `LOCALAPPDATA`, Compose defaults to `./TailorSpadi/storage`. Shoppers and tailors receive TailorSpadi image URLs with either provider. The API checks access and returns the image bytes.

When upgrading an existing installation from the `api-storage` named volume, stop the API before recreating its container. Copy its old `/app/storage/.` contents to a staging directory with `docker compose cp`, then merge missing files into the host directory using their original relative paths. Compare SHA-256 hashes before treating matching paths as duplicates. Resolve any different contents at the same path before switching. Keep the old volume as a backup. Start the API with `docker compose up -d --no-deps api` and restart the gateway to refresh its upstream connection.

The production API defaults to Cloudinary and requires its three credentials at startup. Windows development and the base local Compose stack use disk storage. To run Compose with Cloudinary, set `CLOUDINARY_CLOUD_NAME`, `CLOUDINARY_API_KEY`, and `CLOUDINARY_API_SECRET` in the deployment environment or your ignored `.env` file, then run:

```sh
docker compose -f compose.yaml -f compose.cloudinary.yaml up -d --build
```

For a production deployment outside Compose, supply `Storage__Cloudinary__CloudName`, `Storage__Cloudinary__ApiKey`, and `Storage__Cloudinary__ApiSecret` to the API. The provider is selected by `appsettings.Production.json`. Use a separate Cloudinary product environment for staging and explicitly select `Storage__Provider=Cloudinary` when using the ASP.NET Core `Staging` environment. Only the backend needs credentials.

For an existing catalog, pause uploads during the switch and copy existing files to Cloudinary before enabling the provider. Upload each file as an **authenticated image** with its relative storage path minus the extension as the public ID. Preserve the original format (WebP for photos, PNG for logos). Verify a published photo, a draft preview and a logo through the app before reopening uploads. Switching providers selects where the API reads and writes all images. It does not copy existing files.

### Updating the form style gallery

The business, customer and admin sign-in forms share a gallery with registration, password recovery and business onboarding. Desktop shows the gallery on the left. On small screens the form comes first.

Sign in at `/admin/login`, open **Manage style gallery**, select a photo, enter its name, description and display position, and choose **Upload and publish**. New pages load the updated gallery immediately. Open forms refresh the gallery every 15 seconds and when returning to the tab. Platform admins can edit captions, change display order or remove a style. The gallery is shared across shops. Its metadata is stored in PostgreSQL and uploaded photos use the configured local or Cloudinary image provider. Apply the `PlatformStyleGallery` migration before deploying the updated API.
