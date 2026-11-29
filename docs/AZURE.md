# Azure deployment runbook

## What is prepared

| Component         | Configuration                                                                          |
| ----------------- | -------------------------------------------------------------------------------------- |
| Web + API         | Linux App Service B1, .NET 10; React static assets served by the API                   |
| Database          | PostgreSQL Flexible Server 16, burstable B1ms; private subnet and DNS; 7-day backups   |
| Documents         | Private Azure Blob container; TLS; shared-key access disabled                          |
| Secrets           | Key Vault; app managed identity can read secrets                                       |
| Document scanning | Defender for Storage, capped at 10 GB scanning per month; scan-result Event Grid topic |
| Events            | Service Bus Basic queue; app is a sender; transactional outbox                         |
| Telemetry         | Application Insights + Log Analytics with a daily ingestion cap                        |
| Authentication    | India mobile OTP through MSG91; JWT bearer authorization                               |
| Delivery          | Local PowerShell provisioning or GitHub OIDC app deployments                           |

These resources are billable. Quotas, regional SKU availability and provider registration must be validated in the target subscription. This is a development topology: database high availability, multi-instance outbox coordination, secondary-region disaster recovery, WAF and private storage endpoints are not configured.

## Prerequisites

1. Azure CLI, .NET 10 SDK, Node.js 22+, and PowerShell 7.
2. `az login` to the intended subscription; use a dedicated `rg-after5-dev` resource group.
3. Permission to deploy resources and role assignments in that group. Do not use or modify TelecomIQ resources.
4. MSG91 account, funded delivery route, approved Indian DLT sender/content template, the MSG91 template ID, and an API key. The template must contain the configured OTP variable (`VAR1` by default). Confirm the exact approved message with the SMS provider; no SMS credentials are committed or embedded in the app.
5. A mobile number for the first administrator, supplied as an explicit parameter. It must not already belong to a parent or tutor.

## First deployment

Set `AFTER5_SMS_AUTH_KEY` through your local secret manager or secure terminal input. Do not put the value in chat, source code or shell history. From the repository:

```powershell
./scripts/deploy.ps1 -ResourceGroup rg-after5-dev -Location centralindia -AdminPhone '+91YOURNUMBER' -SmsTemplateId 'YOUR_APPROVED_TEMPLATE_ID'
```

The script creates a temporary parameters file, deploys resources, then deletes the file in a `finally` block. On Linux it restricts file permissions. On shared Windows computers use a private user temp directory. It generates independent JWT/OTP keys, an AES document-encryption key and a scan-webhook secret. Do not rerun the initial script to update an existing environment: that would rotate the document key and make previously encrypted ID fields unreadable. Use the GitHub app deployment workflow for code changes. Use a managed key-rotation process with key versioning before rotating persisted document encryption keys.

The initial app command applies tracked EF migrations, provisions the first admin only if none exists, then starts the API. Migration failure prevents startup. For later production rollout, move migrations to a controlled, backed-up release step using a VNet-connected job, and configure deployment slots on a suitable App Service tier.

## GitHub setup

Create a dedicated private GitHub repository for this project; do not mix it into TelecomIQ. Push this source and preserve `.github/workflows`.

Configure an Entra workload identity / application with a federated credential restricted to the repository's `development` GitHub Environment. Grant only the deployment permissions needed for the After5 App Service. Configure environment variables:

| Variable                | Value                                           |
| ----------------------- | ----------------------------------------------- |
| `AZURE_CLIENT_ID`       | Federated Entra application client ID           |
| `AZURE_TENANT_ID`       | Target tenant ID                                |
| `AZURE_SUBSCRIPTION_ID` | Target subscription ID                          |
| `AZURE_APP_NAME`        | `appName` output from infrastructure deployment |
| `AZURE_APP_URL`         | `appUrl` output from infrastructure deployment  |

Protect the GitHub `development` Environment as appropriate. Run **Deploy After5 to Azure** manually. CI tests the backend/frontend and builds a debug Android APK; deployment builds the connected SPA, packages it with the API and checks readiness.

## Integration acceptance checklist

- Confirm `/health/live` and `/health/ready` return success.
- Confirm two different real Indian mobile numbers receive the configured code. Wrong, expired and replayed codes must fail.
- Create a tutor application; upload a harmless PDF/PNG ID sample and address-proof sample into the isolated development environment. Confirm Pending becomes Clean from Defender events.
- Confirm unscanned files and a harmless scanner test file cannot be viewed or approved. Never use real identity data for integration testing.
- Sign in with the explicitly provisioned administrator; inspect clean document links, which expire after five minutes; approve the sample tutor.
- Confirm only approved profiles are public and their addresses and ID numbers are absent.
- Enroll a sample child, send a lesson request, sign in as the assigned tutor, accept, retrieve the address and exchange messages.
- Confirm a second parent/tutor cannot read those records or change the request.
- Confirm outbox rows reach Service Bus. Monitor retries and dead letters; queued integration events do not automatically send notifications.
- Confirm Application Insights receives request/exception telemetry without OTPs, government ID fields, message text or request bodies.
- Confirm an Android debug build points to the HTTPS API and can complete the same flow.

## Operational limits to address before public launch

Phone/IP quotas are enforced, but provider-level fraud budgets and distributed global rate limits should be added before scaling. Access tokens require OTP reauthentication after expiry or app restart; refresh sessions are intentionally not present. File retention, deletion/export requests, tutor background checks, support and privacy-policy content require operational ownership. Payment collection and payouts are not part of the initial requested flow and are not implemented.

## References

- https://learn.microsoft.com/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0
- https://learn.microsoft.com/azure/app-service/deploy-github-actions
- https://learn.microsoft.com/azure/defender-for-cloud/defender-for-storage-infrastructure-as-code-enablement
- https://docs.msg91.com/en/sms/send-sms
- https://capacitorjs.com/docs/android
