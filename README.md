# After5

After-school home tutoring, starting in Hyderabad. React + TypeScript SPA, a Capacitor Android shell, and a .NET 10 API backed by PostgreSQL on Azure.

## Run the visual preview

Requires Node.js 22+.

```sh
npm ci
npm run dev
```

Without `VITE_API_BASE_URL`, the frontend runs in a clearly labelled in-memory demonstration mode. It never sends SMS, uploads documents, collects real identification, confirms real bookings or takes payments. Use fictional details and the displayed preview code. Refresh clears demo data. Sign out and sign in as a tutor to handle a parent request; the sample tutor account represents Ananya Rao. Demo admin allows exploring the application review UI without making a real verification claim.

## Run the connected application

Requires .NET 10 SDK. The development profile uses local SQLite and development-only OTP responses. No Azure account is required for local API tests.

```sh
dotnet run --project backend/src/After5.Api
```

In a second terminal:

```sh
# bash
VITE_API_BASE_URL=http://localhost:5080 npm run dev
```

PowerShell:

```powershell
$env:VITE_API_BASE_URL='http://localhost:5080'
npm run dev
```

Development admin: `+919999999999`; seeded sample tutor Ananya: `+918000000000`. Development OTP is displayed by the API only in Development. Production uses random codes and a configured MSG91 SMS template. Sample users are never seeded in Production. Local uploads remain unscanned and cannot be approved; local private-document download links are deliberately unavailable. Test live verification against an isolated Azure environment.

## Validate

```sh
npm test
npm run build
dotnet test After5.sln -c Release
```

## Android

The native project is checked in under `android/`. The app uses the same responsive React UI and the same .NET API contracts as the web application. This is a Capacitor hybrid Android application, not React Native.

```sh
# Set this before building a connected Android application:
# VITE_API_BASE_URL=https://your-after5-app.azurewebsites.net
npm run android:sync
npm run android:open
```

Build with Android Studio, JDK 21 and the Android SDK versions specified in `android/variables.gradle`. CI builds a debug APK. Play Store signing, keystore secrets, store listing and release approval are separate release tasks. Never embed API secrets in Vite environment variables or the APK.

## Architecture

The API is a modular monolith with Clean Architecture dependency direction:

- `After5.Domain`: business entities, lesson state transitions and service-area rules.
- `After5.Application`: input contracts, validation and external-service interfaces.
- `After5.Infrastructure`: EF Core, PostgreSQL/SQLite, private Blob storage, AES-GCM field encryption, SMS and Service Bus adapters.
- `After5.Api`: feature endpoints, JWT authentication, role/ownership authorization, health checks, OpenAPI, audit records and an outbox delivery worker.
- `src`: React Router SPA, TanStack Query data fetching and invalidation, accessible Radix dialogs, Lucide icons and responsive custom CSS.

EF Core is the unit of work. Domain transitions enforce valid lesson states. The transactional outbox writes events with the business transaction, then publishes them to Service Bus with stable message IDs. Delivery is at least once: downstream consumers must deduplicate by `MessageId`. The first release provides in-app message polling; mobile push notifications, SMS appointment reminders and downstream event consumers are not implemented.

## Azure deployment

Read [the Azure runbook](docs/AZURE.md). `infra/main.bicep` defines an isolated App Service, privately networked PostgreSQL server, VNet and DNS, private Blob container, Key Vault secrets, managed-identity roles, Service Bus, Application Insights and Defender malware scanning. A second template registers the scan-result webhook after the API is live.

`scripts/deploy.ps1` provisions resources, tests and builds the application, deploys the SPA and API together, waits for readiness, and attaches scan events. Resource creation incurs Azure charges. This repository does not claim that resources have already been created.

## Security boundaries

- Only parents own child records; only assigned tutors can handle their requests.
- Full home addresses are withheld from tutors until a request is accepted.
- Public tutor DTOs exclude addresses, phone numbers, documents and government ID numbers.
- Government ID fields are encrypted with AES-GCM using a Key Vault-backed key.
- Files are limited to 5 MB with extension + signature checks, stored under generated immutable names in private storage, and denied review links until a clean malware scan is recorded.
- Admin review requires the latest ID and address proof to be clean; new uploads and profile edits return the profile to Pending.
- Admin access is provisioned during migration, never granted from public registration.
- Codes expire after five minutes, are HMAC-protected, limited to five verification attempts, consumed atomically, and constrained by IP and phone quotas.
- Access tokens expire after 15 minutes and are held in memory by the clients. Reload/app restart requires sign-in. Refresh sessions and native secure-token persistence are not included in this release.
- In-app messages are scoped to lesson participants, with no general stranger-to-stranger messaging.
- Sensitive request bodies and code values are not logged. Public OpenAPI is disabled in Production.

Before a public launch, configure real SMS delivery, exercise the Azure integration checklist, validate document-review procedures, finalize privacy/consent/retention and account-deletion processes, obtain applicable business/legal review, perform a security review and load test, and configure backups and operational alerts. ID upload + admin review does not claim police background verification.

The brand After5 is a working name; no trademark clearance is claimed.
