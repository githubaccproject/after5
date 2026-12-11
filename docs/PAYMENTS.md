# After5 lesson payments (test-only phase 1)

One accepted lesson request represents one hour, priced at the current server-side tutor rate when the order is first reserved. The existing schema has no monthly plan, agreed price, or lesson duration. Do not use for real funds until those rules, refund/cancellation handling, reconciliation, tax, and Route settlement approvals are completed.

## Setup
1. Create Razorpay test credentials and a separate webhook secret. Never commit secrets.
2. Set Azure App Service environment variables (prefer Key Vault references):
   - Payments__Enabled=true
   - Payments__Razorpay__KeyId=rzp_test_...
   - Payments__Razorpay__KeySecret=<test secret>
   - Payments__Razorpay__WebhookSecret=<independent webhook secret>
3. Configure automatic capture in the test dashboard. Register https://after5tutors.in/api/payments/webhook for payment.captured.
4. Build and test from the repository root: npm ci; npm run build; dotnet test After5.sln -c Release.
5. Generate/inspect migration SQL using the existing design-time factory; back up Neon and apply migration using the existing --migrate command and migration connection. Do not drop tables or use EnsureCreated for production.
6. Build the API publish ZIP with the SPA dist contents copied into wwwroot, following docs/AZURE.md and scripts/deploy.ps1. Upload manually; no deployment was requested from the assistant.
7. Sign in as parent, create a lesson, have the tutor accept, open the parent dashboard, and pay with Razorpay test checkout. Confirm the status, replay the webhook, and check the audit/outbox. Try tampered signatures, another parent's lesson, concurrent clicks, declined requests and failed payments.

## Architecture
Domain state + pricing; Application gateway contract; Infrastructure typed Razorpay client and EF-backed orchestration; API parent-only endpoints and signed webhook; React payment component. One unique order reservation per lesson, unique provider IDs, concurrency token, atomic capture/outbox/webhook record. The order-create call is not automatically retried after ambiguity: a Creating record blocks repeated requests. An operator must look up the receipt (LessonPayments.Id without hyphens) in Razorpay, reconcile the gateway order and record the outcome before a retry. Never delete a reservation merely because checkout timed out. An automated recovery worker and operator UI are not included.

Captured funds are not refunded or transferred by this test module. Native Android checkout/UPI, recurring billing, real mode, refunds, payment reconciliation, settlement, commission and financial reporting are deliberately not included. The existing accepted-lesson/address flow is unchanged. Review CSP and checkout across browsers before enabling. Disable new checkout via Payments__Enabled=false; preserve webhook secret to process outstanding callbacks. No live keys are accepted.
