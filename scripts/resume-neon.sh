#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
export PATH="$HOME/after5-dotnet:$PATH"
app=after5-dev-3q4it6kx3g5q2
rg=rg-after5-dev
python scripts/configure-neon-app.py
az webapp config set -g "$rg" -n "$app" --generic-configurations '{"healthCheckPath":"/health/live"}' --output none
npm ci
npm test
VITE_API_BASE_URL=same-origin npm run build
dotnet test After5.sln -c Release
mkdir -p backend/src/After5.Api/wwwroot
cp -r dist/. backend/src/After5.Api/wwwroot/
dotnet publish backend/src/After5.Api -c Release -o artifacts/api
python - <<'PYCODE'
import shutil
shutil.make_archive('artifacts/after5','zip','artifacts/api')
PYCODE
az webapp deploy -g "$rg" -n "$app" --src-path artifacts/after5.zip --type zip --output none
printf 'Code deployment submitted. Check /health/ready and custom domain before declaring live.\n'
