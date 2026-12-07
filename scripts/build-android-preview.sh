#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
npm ci
VITE_API_BASE_URL=same-origin npm run build
AFTER5_ANDROID_PREVIEW=1 npx cap sync android
(cd android && ./gradlew :app:assembleDebug --no-daemon)
printf 'Preview APK: android/app/build/outputs/apk/debug/app-debug.apk\n'
