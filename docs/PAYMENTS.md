# After5 Cashfree payments — sandbox-only

## Setup
Use the existing feature branch feature/cashfree-payments, not the earlier Razorpay branch. No Razorpay credentials are used. This module targets one accepted one-hour lesson using the tutor rate at order reservation. It is not a monthly plan.

1. In Cashfree Payment Gateway dashboard switch to sandbox/test mode and obtain App ID (client ID) and secret. Configure these app settings in Azure (prefer Key Vault references):
   - Payments__Enabled=false (enable after successful build, migration and isolated testing)
   - Payments__Cashfree__Environment=Sandbox
   - Payments__Cashfree__ClientId=<sandbox App ID>
   - Payments__Cashfree__ClientSecret=<sandbox secret>
2. Whitelist the HTTPS checkout domain in Cashfree as applicable. Configure sandbox payment success webhook at https://after5tutors.in/api/payments/webhook (prefer separate staging URL when available). Subscribe to PAYMENT_SUCCESS_WEBHOOK, API version 2025-01-01 where supported. Signature is verified with the PG client secret, x-webhook-timestamp + raw body, HMAC-SHA256, Base64.
3. Run npm ci; npm test; npm run build; dotnet test After5.sln -c Release. Check EF migration consistency with dotnet ef migrations has-pending-model-changes for PostgreSQL.
4. Backup Neon and apply the existing LessonPayments migration with --migrate using the PostgreSQL migration connection. If earlier migration was applied, do not recreate tables. Do not reuse this module against any existing Razorpay orders: reconcile and explicitly migrate legacy records first.
5. Package SPA + API using docs/AZURE.md and the existing deployment process. Upload manually; do not rerun provisioning.
6. Test Cashfree modal checkout on HTTPS, including CSP in browser console, failed/cancelled payments, Google-only accounts, duplicate clicks, wrong owner, raw webhook signature, repeated/concurrent webhook, and API verification. No secrets in React or GitHub.

## Design
IPaymentGateway abstracts the provider. CashfreeGateway uses the sandbox endpoint and API version 2025-01-01. The server converts integer paise to decimal INR for the API. Deterministic order ID after5_<payment GUID> and UUID idempotency key; unique RequestId and provider IDs prevent multiple orders. A reservation is saved before the external call. Existing orders are fetched, not blindly recreated; ambiguous missing or expired orders require operator reconciliation. Captured state is recorded only after Cashfree order PAID and exactly one matching SUCCESS transaction, with amount/currency validation. Signed success webhooks deduplicate by cf_payment_id and atomically record payment/audit/outbox/event. Browser callbacks never mark payments paid. A Google-only account can provide a checkout contact phone; it does not become verified identity. No new schema change relative to the previous payment branch.

## Limits
Sandbox only (hardcoded endpoint/SDK), web only (native Capacitor checkout hidden), no live charges, no refunds, no recurring plans, no Easy Split vendors, commissions or settlements, no automated recovery for expired/missing orders. Do not collect funds until operational, compliance, refund, agreed-price, duration and settlement workflows are implemented and verified. The existing accepted lesson/address flow is unchanged. CSP may need narrowly scoped additional Cashfree origins after browser integration testing. Disabling new checkout preserves signed webhook processing as long as sandbox credentials remain configured.
