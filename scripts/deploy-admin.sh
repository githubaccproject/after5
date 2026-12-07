#!/usr/bin/env bash
# Run manually in Azure Cloud Shell. Uses existing settings and managed identity.
set -euo pipefail
rg=rg-after5-dev
app=after5-dev-3q4it6kx3g5q2
package="${1:-$HOME/After5-Admin.zip}"
if [[ ! -f "$package" ]]; then echo 'Upload/extract After5-Admin.zip first, or pass its path.'; exit 1; fi
read -r -p 'Authorised Google admin email: ' admin_email
if [[ ! "$admin_email" =~ ^[^[:space:]@]+@[^[:space:]@]+\.[^[:space:]@]+$ ]]; then echo 'Invalid email'; exit 1; fi
az webapp config appsettings set -g "$rg" -n "$app" --settings "Admin__GoogleEmail=$admin_email" --output none
az webapp config set -g "$rg" -n "$app" --startup-file 'dotnet After5.Api.dll --migrate && dotnet After5.Api.dll' --output none
az webapp deploy -g "$rg" -n "$app" --src-path "$package" --type zip --output none
curl --fail --retry 12 --retry-delay 5 --retry-all-errors --max-time 30 https://after5tutors.in/health/ready
printf '\nOpen https://after5tutors.in/admin and sign in with the configured account.\n'
