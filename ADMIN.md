# After5 admin pilot

## Access

Open `/admin` in a desktop/mobile web browser and sign in with the owner-authorised Google account. Configure `Admin__GoogleEmail` privately in App Service. No email is hardcoded in this repository. Existing `Google__ClientId` and Google authorised JavaScript origins are reused. Only verified Google-managed Gmail/Workspace identities may bootstrap administrator access. The account must exactly match the configured email. Changing this setting removes the old Google admin's API access immediately. Do not use email suffix or public role selection as admin authorisation. A former learner who signs in through this explicitly configured owner flow is promoted; their previous session is revoked. Phone-only accounts are not automatically linked. Enable Google 2-Step Verification on the owner account; the application does not itself enforce Google MFA.

Production administrator OTP login is disabled. Learner/tutor Google login remains separate. Local development tests still use fixture OTP identities. Native Android Google login remains pending; use Chrome for the admin pilot. Browser reload requires signing in again; access tokens are memory-only and expire after 15 minutes. A 401 clears the app session/cache.

## Workspace

- Dashboard: actual learner/tutor counts, pending/approved profiles, suspensions and requests.
- Tutor verification: existing private document review with malware-scan requirement; mandatory review reason recorded in the activity log. Malware scanning is not identity/background verification.
- Users: paginated search and role filter. Suspend/reactivate with reason and optimistic version checks. Admin accounts cannot be suspended from this screen. Suspensions block sign-in and every existing API token. Reactivation requires a new login and never revives old tokens. Suspended tutors disappear from public discovery.
- Tuition requests: paginated status monitoring; does not expose children's full addresses, documents or private chat contents.
- Settings: toggle existing supported subjects and Hyderabad localities. Non-empty selections, concurrent-edit protection, persistence, public config and registration validation. Existing records remain intact. Adding arbitrary subjects or cities is outside this pilot.
- Activity log: paginated audit events with actor, target, time and decision reason. No public audit endpoint.

The pilot has Admin, Tutor and Parent (public label Learner) roles. Staff delegation and changing other users' roles are deliberately absent. Existing public learner/tutor account linking or multi-role support is not introduced.

## Deploy manually

1. GitHub Actions -> **Build After5 deployment package** -> Run workflow on main.
2. Download `after5-admin-deployment` and extract the outer artifact ZIP to obtain `After5-Admin.zip`.
3. Upload `After5-Admin.zip` to Azure Cloud Shell.
4. Run `scripts/deploy-admin.sh` from a fresh checkout, or use the equivalent CLI commands below. All existing Google/Key Vault/Storage/Service Bus settings are preserved.

```bash
az webapp config appsettings set -g rg-after5-dev -n after5-dev-3q4it6kx3g5q2 --settings 'Admin__GoogleEmail=YOUR_ADMIN_GOOGLE_EMAIL' --output none
az webapp config set -g rg-after5-dev -n after5-dev-3q4it6kx3g5q2 --startup-file 'dotnet After5.Api.dll --migrate && dotnet After5.Api.dll' --output none
az webapp deploy -g rg-after5-dev -n after5-dev-3q4it6kx3g5q2 --src-path "$HOME/After5-Admin.zip" --type zip --output none
curl --fail https://after5tutors.in/health/ready
```

The AdminOperations migration adds suspension/session-version fields, activity details and service settings. No tables or existing accounts are deleted. The existing **Deploy After5 to Azure** workflow is another manual path if Azure OIDC variables/permissions are already configured; set the admin email privately before running it. Both workflows build the SPA with `VITE_API_BASE_URL=same-origin` to preserve Google nonce cookies. Do not automatically deploy on push.

Before launching, manually verify owner login succeeds, another Google account is denied at `/admin`, each dashboard tab loads, review requires a reason, and suspension/reactivation behave correctly. Automated tests use simulated Google identities; they are not proof that the production OAuth client is configured. No Azure/Google settings are changed by the code push.
