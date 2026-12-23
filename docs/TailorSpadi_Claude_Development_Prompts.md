# TailorSpadi — Claude Development Prompts

This document contains the modular prompts for building **TailorSpadi**, a multi-tenant tailoring SaaS platform using:

- **Frontend:** React + TypeScript + Vite
- **Backend:** ASP.NET Core Web API + C#
- **Framework:** .NET 10
- **Database:** Progress OpenEdge
- **Real-time:** SignalR
- **Containers:** Docker
- **Development:** Visual Studio for the .NET solution/backend

The project should be implemented one module at a time. Each module should be completed, tested, and working before moving to the next module.

---

# Module 1 — Project Foundation and Architecture

```text
You are a senior software architect and full-stack engineer.

We are building a production-ready SaaS platform called TailorSpadi.

TailorSpadi is a multi-tenant ecommerce and tailoring production-management platform for tailors/fashion designers.

IMPORTANT TECHNOLOGY REQUIREMENTS:

Backend:
- C#
- ASP.NET Core Web API
- .NET 10
- REST APIs
- SignalR for real-time updates
- Docker
- Swagger/OpenAPI
- Serilog
- JWT authentication
- Background Worker Services

Frontend:
- React
- TypeScript
- Vite
- React Router
- Axios
- TanStack Query
- React Hook Form
- Bootstrap
- Responsive design

Database:
- Progress OpenEdge Database

Development environment:
- Visual Studio for the .NET solution/backend
- React can be developed through Visual Studio/VS Code
- The final system must run with Docker

IMPORTANT:
The frontend MUST be React.

Do NOT use:
- ASP.NET MVC views
- Razor Pages
- Razor UI
- Blazor
- jQuery for the frontend

ASP.NET Core should expose APIs consumed by React.

==================================================
PRODUCT CONCEPT
==================================================

A tailor visits:

https://tailorspadi.com

They can register and create their business.

During onboarding they provide:

- Business name
- Business description
- Logo
- Primary business color
- Secondary business color
- Phone
- WhatsApp
- Email
- Business address

After onboarding, TailorSpadi generates a unique subdomain.

Example:

https://johnfashion-001.tailorspadi.com

That URL becomes the tailor's public ecommerce website.

Customers can visit the website and:

- Browse styles
- Search styles
- View style details
- Select options
- Provide measurements
- Add special instructions
- Place orders
- Pay
- Track production
- Receive notifications

The tailor has a backoffice where they can:

- View dashboard
- Manage styles
- Manage categories
- Manage customers
- Manage measurements
- Manage orders
- Manage production
- Manage staff
- Manage payments
- Manage notifications
- Manage website settings
- View reports

Tailors must also be able to create customers and orders manually for people who walk into their physical shop.

==================================================
MULTI-TENANCY
==================================================

This is a MULTI-TENANT SaaS application.

Example tenants:

johnfashion-001.tailorspadi.com
maryfashion-002.tailorspadi.com
abdulfashion-003.tailorspadi.com

All tenants use the same React application and backend.

The tenant must be resolved from the hostname/subdomain.

Example:

Request:

johnfashion-001.tailorspadi.com

↓

Tenant Resolver

↓

TenantId = X

↓

Load tenant configuration

↓

Load tenant's styles/customers/orders/etc.

Tenant A must NEVER be able to access Tenant B's:

- Customers
- Orders
- Styles
- Measurements
- Payments
- Staff
- Reports
- Settings

Every tenant-owned database record must have TenantId where appropriate.

Do not create a separate React application for each tailor.

Use one shared storefront React application.

==================================================
DOMAIN ARCHITECTURE
==================================================

Public platform:

https://tailorspadi.com

Tailor registration:

https://tailorspadi.com/register

Tailor login:

https://tailorspadi.com/login

Tailor backoffice:

https://tailorspadi.com/backoffice

Platform administration:

https://tailorspadi.com/admin

Tailor storefront:

https://businessname-001.tailorspadi.com

The system must support wildcard subdomains.

The architecture must account for:

*.tailorspadi.com

==================================================
ARCHITECTURAL APPROACH
==================================================

Do NOT immediately create 15 independent microservices.

Use a modular architecture that can evolve into microservices.

The initial system can be a modular monolith or a small number of deployable services, but boundaries must be clearly separated so modules can later become independent microservices.

Recommended conceptual modules:

1. Identity
2. Tenant
3. Catalog
4. Customer
5. Cart
6. Order
7. Production
8. Payment
9. Notification
10. Staff
11. Reporting
12. Platform Administration

The architecture must allow future extraction of these modules into independent services.

==================================================
REAL-TIME
==================================================

Use ASP.NET Core SignalR for real-time order production tracking.

Example:

Tailor changes:

Sewing → Finishing

The customer's React application should receive the update without requiring a page refresh.

==================================================
BACKGROUND PROCESSING
==================================================

Create an architecture for background processing using .NET Worker Service.

Background processing will eventually handle:

- Email notifications
- SMS notifications
- WhatsApp notifications
- Scheduled reminders
- Overdue order checks
- Payment reconciliation
- Other asynchronous tasks

Do not make API requests wait for unnecessary external operations.

==================================================
MESSAGING
==================================================

Design the system so domain events can eventually be published through a message broker such as RabbitMQ.

Examples:

OrderCreated
PaymentCompleted
ProductionStarted
ProductionStatusChanged
OrderCompleted
OrderDelivered

Do not over-engineer the first implementation, but create clean abstractions.

==================================================
DATABASE
==================================================

Use Progress OpenEdge as the database.

IMPORTANT:

Do not assume SQL Server-specific functionality is automatically available in Progress OpenEdge.

Before implementing database access:

1. Identify the appropriate Progress OpenEdge .NET database provider/driver.
2. Verify what ORM/EF Core functionality is supported.
3. If full EF Core support is not appropriate, use a repository/data-access abstraction with the supported provider.
4. Keep Progress-specific database logic isolated inside the infrastructure/data-access layer.

Do not scatter database-specific SQL throughout business logic.

==================================================
SOLUTION STRUCTURE
==================================================

Create a professional Visual Studio solution.

Suggested structure:

TailorSpadi.sln

src/

Backend/

TailorSpadi.Api
TailorSpadi.Application
TailorSpadi.Domain
TailorSpadi.Infrastructure

Modules/

TailorSpadi.Identity
TailorSpadi.Tenant
TailorSpadi.Catalog
TailorSpadi.Customer
TailorSpadi.Order
TailorSpadi.Production
TailorSpadi.Payment
TailorSpadi.Notification
TailorSpadi.Staff
TailorSpadi.Reporting

Workers/

TailorSpadi.Worker

Frontend/

tailorspadi-storefront
tailorspadi-backoffice
tailorspadi-admin

BuildingBlocks/

Common
Authentication
MultiTenancy
Messaging
Logging

Tests/

TailorSpadi.UnitTests
TailorSpadi.IntegrationTests

You may improve this structure if you have a better production-ready design.

==================================================
FRONTEND ARCHITECTURE
==================================================

Create React applications using TypeScript.

Storefront:

Used by customers.

Backoffice:

Used by tailor owners and staff.

Admin:

Used by TailorSpadi platform administrators.

Use:

- React Router
- Axios
- TanStack Query
- React Hook Form
- Bootstrap
- TypeScript strict mode

Create reusable components and services.

Do not put API calls directly inside UI components where avoidable.

==================================================
DOCKER
==================================================

Prepare the solution for Docker deployment.

Create appropriate Dockerfiles and Docker Compose configuration.

The architecture should eventually support containers such as:

tailorspadi-storefront
tailorspadi-backoffice
tailorspadi-admin
tailorspadi-api
tailorspadi-worker

Do not create unnecessary containers for every small module.

==================================================
SECURITY
==================================================

Design for:

- JWT authentication
- Role-based authorization
- Permission-based authorization
- Tenant isolation
- Input validation
- Secure file uploads
- Password hashing
- HTTPS
- CORS
- Rate limiting
- Secure secrets
- Audit logging

Roles should eventually include:

PlatformAdmin
TenantOwner
TenantManager
TenantStaff
Customer

==================================================
WHAT I WANT YOU TO DO NOW
==================================================

DO NOT implement the complete TailorSpadi application yet.

This is MODULE 1.

First:

1. Analyze the requirements.
2. Propose the final architecture.
3. Create the Visual Studio solution.
4. Create the initial ASP.NET Core projects.
5. Create the initial React projects.
6. Create the shared project/build configuration.
7. Create Docker configuration.
8. Create configuration/environment structure.
9. Create the initial health-check endpoint.
10. Configure Swagger.
11. Configure Serilog.
12. Configure CORS appropriately for the React applications.
13. Create the basic project dependencies.
14. Create initial README documentation.
15. Create the foundational multi-tenancy abstraction, but do not implement the complete tenant system yet.
16. Create the foundational authentication abstraction, but do not implement complete registration/login yet.
17. Create appropriate unit/integration test projects.

IMPORTANT:

Do not implement:
- Ecommerce
- Checkout
- Orders
- Payments
- Production
- Customer management
- Staff management

Those will be implemented in later modules.

Before writing substantial code, explain any architectural decisions that materially affect future modules.

When finished, provide:

1. Complete folder/project structure
2. Projects created
3. NuGet packages used
4. NPM packages used
5. Docker files created
6. Configuration files
7. How to run locally
8. How to run using Docker
9. How to open and run the backend in Visual Studio
10. How to run the React applications
11. How to verify the health endpoint
12. Any Progress OpenEdge provider/setup requirements
13. Any decisions that must be made before Module 2

Do not move to Module 2 until Module 1 is complete and working.
```

---

# Module 2 — Authentication + Tailor Registration

```text
Continue the TailorSpadi project from Module 1.

Do not redesign the existing architecture unless there is a genuine technical problem.

Implement:

# AUTHENTICATION

Create secure authentication for:

- Platform administrators
- Tailor owners
- Tailor staff
- Customers

Use ASP.NET Core authentication with JWT for the React applications.

Implement:

- Registration
- Login
- Logout
- Refresh token
- Forgot password
- Reset password
- Password hashing
- Account activation/deactivation
- Role/permission foundation

Do not store passwords in plain text.

==================================================
TAILOR REGISTRATION
==================================================

A new tailor should register using:

- First name
- Last name
- Email
- Phone
- Password
- Confirm password

After registration, create the user account.

The user then goes through business onboarding.

==================================================
BUSINESS ONBOARDING
==================================================

Create a multi-step onboarding UI in React.

STEP 1:

Business information:

- Business name
- Business description
- Phone
- WhatsApp
- Email
- Address
- City
- State
- Country

STEP 2:

Branding:

- Logo
- Primary color
- Secondary color

STEP 3:

Subdomain.

Generate a unique subdomain.

Example:

Business name:

John & Sons Fashion

Possible subdomain:

john-sons-fashion-001

Final URL:

https://john-sons-fashion-001.tailorspadi.com

Rules:

- Normalize business name
- Generate URL-safe slug
- Check uniqueness
- Prevent reserved words
- Handle duplicate names
- Generate numeric suffix when required
- Store the final unique subdomain

STEP 4:

Confirmation:

Display:

"Your TailorSpadi website is ready."

Show:

Visit Website
Go to Backoffice

==================================================
TENANT CREATION
==================================================

Create the tenant/business record.

Associate the owner with the tenant.

The owner must automatically become TenantOwner.

Implement strict tenant isolation.

==================================================
FILE UPLOAD
==================================================

Implement logo upload.

Validate:

- File type
- File size
- Extension
- MIME type

Do not trust the extension supplied by the browser.

Create an abstraction for file storage so local storage can be used during development and cloud storage can be added later.

==================================================
SUBDOMAIN
==================================================

Create a tenant resolver.

Given:

john-sons-fashion-001.tailorspadi.com

the backend must resolve:

TenantId

All subsequent tenant queries must use that tenant context.

Do not trust TenantId supplied by the client.

==================================================
REACT
==================================================

Implement:

/register
/login
/forgot-password
/reset-password
/onboarding

Use:

- React Hook Form
- TypeScript
- Axios
- TanStack Query
- Bootstrap

Handle:

- Validation
- Loading states
- Errors
- Success messages
- Authentication state

==================================================
SECURITY
==================================================

Protect against:

- Duplicate registration
- Unauthorized tenant access
- IDOR
- Invalid file uploads
- Weak passwords
- Token misuse
- Cross-tenant access

==================================================
TESTING
==================================================

Create tests for:

- Registration
- Login
- Tenant creation
- Duplicate email
- Duplicate subdomain
- Tenant resolution
- Unauthorized access
- Cross-tenant access
- File validation

At the end provide:

- Database changes
- API endpoints
- React routes
- Files created/modified
- Test results
- How to test manually
- Any configuration required

Do not implement ecommerce or orders yet.
```

---

# Module 3 — Public Tailor Storefront

```text
Continue the existing TailorSpadi project.

Implement the public React ecommerce storefront.

The same React application must serve every tailor.

Example:

https://johnfashion-001.tailorspadi.com

https://maryfashion-002.tailorspadi.com

Do NOT create separate frontend applications for each tenant.

==================================================
TENANT RESOLUTION
==================================================

Read the browser hostname.

Example:

johnfashion-001.tailorspadi.com

Resolve the tenant through the backend.

Load:

- Business name
- Logo
- Primary color
- Secondary color
- Description
- Contact information
- Social media
- Store settings

==================================================
DYNAMIC BRANDING
==================================================

The storefront must dynamically use:

Primary color
Secondary color
Logo
Business name

The React UI should apply the colors consistently to:

- Header
- Buttons
- Links
- Cards
- Navigation
- Footer
- Important UI elements

Do not hard-code a tenant's branding.

==================================================
HOMEPAGE
==================================================

Create:

Header
Hero carousel
Featured styles
Categories
Latest styles
Popular styles
About business
Contact
Footer

If the tenant has no styles:

Show a professional empty state.

==================================================
STYLE LISTING
==================================================

Implement:

- Search
- Category filter
- Pagination
- Sorting
- Featured styles
- Price
- Availability
- Responsive cards

==================================================
STYLE DETAILS
==================================================

Display:

- Multiple images
- Name
- Description
- Price
- Category
- Available colors
- Fabric options
- Size/options
- Estimated production time
- Additional instructions

Create:

/styles
/styles/:slug

Use SEO-friendly URLs.

==================================================
RESPONSIVE DESIGN
==================================================

The storefront must work properly on:

Mobile
Tablet
Desktop

==================================================
IMPORTANT
==================================================

Do NOT implement:

- Checkout
- Payment
- Cart persistence
- Production tracking

Those will be implemented later.

At the end provide:

- API endpoints
- React routes
- Components
- Database changes
- Files created/modified
- Testing instructions
```

---

# Module 4 — Styles & Catalog Backoffice

```text
Continue the TailorSpadi project.

Implement the tailor's catalog and style management system.

The tailor must be able to manage everything from the React backoffice.

==================================================
STYLE

A style should support:

- Id
- TenantId
- Name
- Slug
- Description
- Category
- Price
- OldPrice
- Status
- Featured
- AvailableForOrder
- EstimatedProductionDays
- CreatedAt
- UpdatedAt

==================================================
STYLE OPTIONS

Support:

- Colors
- Fabrics
- Sizes
- Custom options

Design this so additional option types can be added later.

==================================================
IMAGES

Support multiple images per style.

Implement:

- Upload
- Delete
- Reorder
- Primary image
- Image validation

Use a storage abstraction.

Do not store large binary files directly in the database unless the architecture specifically requires it.

==================================================
CATEGORIES

Implement:

- Create
- Edit
- Delete
- Activate/deactivate
- Sort order

Categories must be tenant-aware if they are tenant-specific.

Allow a future global category system managed by TailorSpadi administrators.

==================================================
BACKOFFICE

Create:

/backoffice/styles
/backoffice/styles/create
/backoffice/styles/:id
/backoffice/styles/:id/edit

Implement:

- Search
- Filtering
- Pagination
- Create
- Edit
- Delete
- Publish/unpublish
- Featured/unfeatured

Use proper confirmation dialogs.

Handle:

- Loading
- Empty states
- Validation
- Errors
- Success messages

==================================================
SECURITY

A tailor can ONLY manage styles belonging to their tenant.

Test cross-tenant access.

At the end provide:

- Database schema changes
- API endpoints
- React components
- Authorization rules
- Tests
- Manual testing instructions
```

---

# Module 5 — Customer + Measurements + Cart

```text
Continue the TailorSpadi project.

Implement customer management, measurement management and ecommerce cart functionality.

==================================================
CUSTOMER ACCOUNT
==================================================

Customers can:

- Register
- Login
- Logout
- View profile
- Edit profile
- Manage addresses
- View orders

A customer can potentially use multiple TailorSpadi stores.

Do not incorrectly make a customer globally belong to only one tenant.

Where appropriate, create a tenant-customer relationship.

==================================================
MEASUREMENTS
==================================================

Customers can create multiple measurement profiles.

Examples:

- Senator
- Native Wear
- Shirt
- Trouser
- Agbada
- Dress
- Custom

Measurements should be flexible.

A measurement profile can contain fields such as:

- Neck
- Shoulder
- Chest
- Waist
- Hip
- Sleeve
- Length
- Trouser length
- Thigh
- Ankle
- Custom measurements

Do not hard-code the system so that adding a new measurement requires a database migration.

Design a flexible measurement model.

Customers can:

- Create
- Edit
- Delete
- View
- Select measurement profiles

==================================================
IMPORTANT ORDER REQUIREMENT
==================================================

When an order is eventually created, the system MUST store a snapshot of the measurements used for that order.

If the customer changes their measurement later, the historical order must not change.

==================================================
CART
==================================================

Implement:

- Add style
- Remove style
- Update quantity
- Select options
- Select measurement
- Special instructions
- Cart totals

Support guest cart where practical.

When a guest logs in, merge the guest cart into their customer cart.

==================================================
BACKOFFICE CUSTOMER MANAGEMENT
==================================================

Tailors can:

- View customers
- Search customers
- Create customers
- Edit customers
- View measurements
- View order history

A tailor can create a customer manually for a walk-in customer.

==================================================
TENANT SECURITY
==================================================

Every customer/tenant operation must enforce tenant boundaries.

At the end provide:

- Database changes
- APIs
- React routes
- Cart architecture
- Measurement architecture
- Tests
- Manual test steps
```

---

# Module 6 — Orders + Production

```text
Continue the TailorSpadi project.

Implement the complete order and garment production management system.

There are two order sources:

1. Customer ecommerce order
2. Walk-in/manual order created by the tailor

Both MUST use the same order and production system.

==================================================
ORDER
==================================================

Order should contain:

- OrderId
- TenantId
- OrderNumber
- Customer
- Source
- OrderDate
- StartDate
- ExpectedDeliveryDate
- ActualCompletionDate
- PaymentStatus
- ProductionStatus
- DeliveryStatus
- CustomerNotes
- InternalNotes
- TotalAmount

Order items should preserve historical:

- Style
- Style name
- Price
- Quantity
- Options
- Measurements

Do not depend on the current style record for historical order information.

==================================================
PRODUCTION STATUS
==================================================

Implement:

Order Placed
Payment Confirmed
Measurement Confirmed
Cutting
Sewing
Finishing
Quality Check
Ready for Pickup
Out for Delivery
Delivered
Cancelled

Design this so additional production stages can be added later.

==================================================
STATUS HISTORY
==================================================

Every status change must be recorded.

Store:

- OrderId
- PreviousStatus
- NewStatus
- ChangedBy
- ChangedAt
- Note

Never simply overwrite the current status without recording history.

==================================================
WALK-IN ORDERS
==================================================

Tailor can:

- Search customer
- Create customer
- Select existing customer
- Add style
- Create custom style/order description
- Enter measurements
- Set price
- Set start date
- Set expected delivery date
- Add internal notes
- Create order

==================================================
BACKOFFICE
==================================================

Implement:

/backoffice/orders
/backoffice/orders/:id

Features:

- Search
- Filter
- Status filter
- Date filter
- Customer filter
- Overdue orders
- Order details
- Update production status
- Add notes
- View status history

==================================================
CUSTOMER TRACKING
==================================================

Create a customer-facing tracking page.

Example:

Order #TSP-000123

✓ Order Confirmed
✓ Measurement Confirmed
✓ Cutting
● Sewing
○ Finishing
○ Quality Check
○ Ready for Pickup
○ Delivered

Show:

- Order date
- Expected delivery date
- Current stage
- Timeline
- Items
- Amount

==================================================
SIGNALR
==================================================

Use ASP.NET Core SignalR.

When a tailor updates production status:

Backend
→ SignalR
→ Customer React application

The customer's order tracking page should update without a page refresh.

Ensure SignalR connections are tenant/order authorized.

A customer must NEVER receive updates for another customer's order.

==================================================
OVERDUE ORDERS
==================================================

Identify orders whose expected delivery date has passed and which are not completed.

Display them prominently in the backoffice.

At the end provide:

- Database changes
- APIs
- SignalR implementation
- React pages
- Production workflow
- Authorization
- Tests
- Manual testing steps
```

---

# Module 7 — Payments + Notifications + Delivery

```text
Continue the TailorSpadi project.

Implement payment, delivery and notification foundations.

==================================================
PAYMENTS
==================================================

Design a provider-independent payment architecture.

Potential providers:

- Paystack
- Flutterwave

Do not tightly couple the business logic to either provider.

Create:

IPaymentProvider

or an equivalent abstraction.

Support:

- Initialize payment
- Payment reference
- Verify payment
- Successful payment
- Failed payment
- Pending payment
- Refund foundation

IMPORTANT:

Never trust payment amount supplied by the browser.

Calculate the authoritative amount on the server.

Store:

- TenantId
- Customer
- Order
- Amount
- Currency
- Provider
- ProviderReference
- Status
- CreatedAt
- PaidAt

==================================================
DELIVERY
==================================================

Support:

- Pickup
- Delivery
- Delivery address
- Delivery fee
- Delivery status
- Delivery notes

Design for future integration with logistics providers.

==================================================
NOTIFICATIONS
==================================================

Create a notification abstraction supporting:

- In-app
- Email
- SMS
- WhatsApp

Events:

- Account created
- Order placed
- Payment confirmed
- Production started
- Production status changed
- Order completed
- Ready for pickup
- Out for delivery
- Delivered
- Upcoming delivery
- Overdue order

Do not directly call external providers from controllers.

Use notification services/background workers.

==================================================
BACKGROUND WORKER
==================================================

Use the TailorSpadi Worker project.

Move asynchronous notification processing to the worker.

Design it so RabbitMQ can be introduced without rewriting business logic.

==================================================
SECURITY
==================================================

Payment webhooks must:

- Verify authenticity
- Be idempotent
- Not create duplicate payments/orders
- Log important events

At the end provide:

- Payment architecture
- Notification architecture
- Delivery architecture
- Database changes
- Worker changes
- API endpoints
- Tests
- Configuration requirements
```

---

# Module 8 — Staff, Permissions & Dashboard

```text
Continue the TailorSpadi project.

Implement the tailor backoffice dashboard and staff/permission system.

==================================================
DASHBOARD
==================================================

Display:

- Total orders
- Pending orders
- Orders in production
- Completed orders
- Ready orders
- Overdue orders
- Today's orders
- Revenue
- Upcoming deliveries

Production overview:

- Cutting
- Sewing
- Finishing
- Quality Check
- Ready

Recent orders.

Upcoming deliveries.

==================================================
STAFF
==================================================

Support:

- Owner
- Manager
- Receptionist
- Cutter
- Tailor/Sewer
- Finishing Staff

Implement:

- Invite staff
- Accept invitation
- Activate/deactivate
- Remove
- Assign role
- Permissions

==================================================
PERMISSIONS
==================================================

Use permission-based authorization.

Examples:

ViewStyles
CreateStyles
EditStyles
DeleteStyles

ViewOrders
CreateOrders
EditOrders
UpdateProductionStatus

ViewCustomers
CreateCustomers
EditCustomers

ViewPayments
ViewReports

ManageBusiness
ManageStaff

==================================================
IMPORTANT
==================================================

Authorization must be enforced in the backend.

Do not rely only on hiding buttons in React.

A user who manually calls the API must still be denied access if they lack permission.

Tenant isolation must apply to every operation.

At the end provide:

- Permission matrix
- Database changes
- API changes
- React pages
- Authorization implementation
- Tests
```

---

# Module 9 — Platform Admin + Subscription

```text
Continue the TailorSpadi project.

Implement the TailorSpadi platform administrator system.

This is separate from the tailor backoffice.

==================================================
PLATFORM ADMIN
==================================================

Platform administrators can:

- View all tenants
- Search tenants
- View tenant details
- Activate tenant
- Suspend tenant
- Deactivate tenant
- View tenant statistics
- View platform statistics

==================================================
PLATFORM DASHBOARD
==================================================

Show:

- Total tailors
- Active tailors
- Suspended tailors
- Total customers
- Total orders
- Total revenue
- New registrations
- Active subscriptions

==================================================
SUBSCRIPTIONS
==================================================

Prepare the platform for SaaS subscription plans.

Create:

Plan
Subscription
SubscriptionFeature
SubscriptionLimit

Support:

- Trial
- Active
- Expired
- Cancelled
- Suspended

Do not hard-code pricing into application logic.

The platform should be able to configure plans later.

Potential limits:

- Number of styles
- Number of staff
- Number of orders
- Storage
- Advanced features

==================================================
PLATFORM SECURITY
==================================================

PlatformAdmin must be completely separated from:

TenantOwner
TenantStaff
Customer

A normal tenant user must never be able to access platform admin endpoints.

Test authorization explicitly.

At the end provide:

- Database changes
- Admin APIs
- React admin pages
- Permission model
- Subscription architecture
- Tests
```

---

# Module 10 — Production Hardening

```text
The major TailorSpadi features have now been implemented.

Do NOT introduce major new functionality.

Perform a complete production-readiness review.

==================================================
SECURITY
==================================================

Review and test:

- Authentication
- Authorization
- JWT
- Refresh tokens
- Tenant isolation
- IDOR
- SQL injection
- XSS
- CSRF where applicable
- CORS
- File upload security
- Password security
- Rate limiting
- Sensitive information exposure
- API security
- SignalR authorization
- Webhook security

==================================================
MULTI-TENANCY
==================================================

Attempt to deliberately access another tenant's:

- Styles
- Customers
- Orders
- Measurements
- Payments
- Staff
- Reports
- Settings

Fix every cross-tenant vulnerability discovered.

==================================================
DATABASE
==================================================

Review:

- Indexes
- Foreign keys
- Constraints
- Unique constraints
- Tenant indexes
- Money/decimal handling
- Date/time handling
- Query performance
- Transactions

Verify Progress OpenEdge compatibility.

Do not introduce SQL Server-specific functionality accidentally.

==================================================
PERFORMANCE
==================================================

Review:

- N+1 queries
- Pagination
- Large datasets
- Image loading
- API response sizes
- React rendering
- Caching opportunities
- Database queries

==================================================
RELIABILITY
==================================================

Review:

- Payment failures
- Duplicate payment webhooks
- Notification failures
- Concurrent order updates
- SignalR disconnect/reconnect
- Background worker failures
- Retry mechanisms
- Transaction boundaries

==================================================
SEO
==================================================

Public tailor storefronts should support:

- Dynamic title
- Meta description
- Open Graph
- Canonical URL
- Sitemap strategy
- Robots configuration
- SEO-friendly style URLs

==================================================
DOCKER
==================================================

Review Dockerfiles.

Ensure:

- Multi-stage builds
- Small production images
- Non-root containers where practical
- Environment variables
- No secrets inside images
- Health checks

Create/verify Docker Compose for local development.

==================================================
PRODUCTION CONFIGURATION
==================================================

Document:

- Environment variables
- Secrets
- Progress OpenEdge connection
- Domain/DNS
- Wildcard DNS
- SSL
- Docker deployment
- Database backups
- Logging
- Monitoring
- Error tracking

==================================================
TESTING
==================================================

Ensure:

- Unit tests
- Integration tests
- API tests
- Authentication tests
- Tenant isolation tests
- Payment webhook tests
- Production workflow tests

At the end provide:

1. Production readiness report
2. Critical issues found
3. Issues fixed
4. Remaining risks
5. Deployment guide
6. Environment variable documentation
7. Docker deployment instructions
8. Wildcard domain configuration instructions
9. Progress OpenEdge production configuration
10. Final recommended architecture
```

---

# Important Instruction for Claude

At the top of every module, include:

> **Do not rewrite or replace working code from previous modules unnecessarily. Inspect the existing implementation first, preserve existing architectural decisions, and only modify previous code when required for the current module.**

This helps prevent unnecessary restructuring and keeps the implementation incremental.

---

# Recommended Development Flow

```text
Module 1
Foundation
   ↓
Module 2
Authentication + Tailor onboarding
   ↓
Module 3
Public storefront
   ↓
Module 4
Style/catalog management
   ↓
Module 5
Customers + measurements + cart
   ↓
Module 6
Orders + production + SignalR
   ↓
Module 7
Payments + delivery + notifications
   ↓
Module 8
Dashboard + staff + permissions
   ↓
Module 9
Platform admin + subscriptions
   ↓
Module 10
Production hardening
```

Each module should be:

1. Implemented
2. Built successfully
3. Tested
4. Run locally
5. Verified with Docker where applicable
6. Reviewed before proceeding to the next module
