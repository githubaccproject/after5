# After5 Android sign-in and reviewer access

This change adds Android Credential Manager Google sign-in and dedicated password-based learner/tutor accounts for Play reviewers. It does not publish a Play release. The existing Google web sign-in and owner-only administrator allowlist remain in use.

## 1. Deploy the API and website

Run **Build After5 deployment package** from [GitHub Actions](https://github.com/githubaccproject/after5/actions/workflows/package.yml) on `main`. Download the `after5-admin-deployment` artifact, upload it to Azure Cloud Shell and run:

```bash
(
  set -e
  unzip -jo "$HOME/after5-admin-deployment.zip" After5-Admin.zip -d "$HOME"
  az webapp config set -g rg-after5-dev -n after5-dev-3q4it6kx3g5q2 \
    --startup-file 'dotnet After5.Api.dll --migrate && dotnet After5.Api.dll' --output none
  az webapp deploy -g rg-after5-dev -n after5-dev-3q4it6kx3g5q2 \
    --src-path "$HOME/After5-Admin.zip" --type zip --output none
  curl --fail --max-time 60 https://after5tutors.in/health/ready
)
```

Startup applies the additive PostgreSQL migration for native challenges and review credentials. No existing user tables or data are deleted. Take the normal Neon backup/restore checkpoint before a production schema change. The API's cryptography dependency is pinned to patched version 10.0.16; keep Azure's managed .NET 10 runtime on the latest security patch as well.

## 2. Configure Android Google OAuth

In the **same Google Cloud project** as the existing web OAuth client, create an **Android** OAuth client:

- Release package: `in.after5.tutors`.
- SHA-1: **Play Console > Test and release > Setup > App signing > App signing key certificate**. Use Play's app signing certificate for Play-installed builds, not the upload certificate.
- For a locally installed release APK, also register its signing certificate SHA-1 as an Android OAuth client.
- Debug builds use `in.after5.tutors.preview` and their debug signing certificate, requiring a separate Android client if you test that build.
- Keep Azure `Google__ClientId` set to the **web** OAuth client ID ending `.apps.googleusercontent.com`. The native SDK uses it as the server audience. No Google client secret or `google-services.json` is required for this flow.

After deploying, upload `scripts/enable-android-origin.py` to Cloud Shell and run `python3 enable-android-origin.py`. It appends the packaged app's `https://localhost` origin while retaining existing explicit origins. Avoid using `same-origin` in Android builds: that would send API calls to the device instead of Azure.

## 3. Configure reviewer accounts privately

After deploying, upload `scripts/configure-review-access.py` to Azure Cloud Shell and run:

```bash
python3 configure-review-access.py
```

The script asks for two unique usernames and passwords. Save them in your password manager. It never prints or stores plaintext passwords. It stores salted PBKDF2-SHA256 verifiers (600,000 iterations) in the existing After5 Key Vault, adds a versionless Key Vault reference, refreshes references and restarts the app. You need permission to set secrets in that vault; it does not grant permissions or expose existing secrets. If setup fails, rerun it after resolving the reported Azure permission/configuration issue.

The API managed identity needs the existing **Key Vault Secrets User** access to this vault. The existing startup command provisions dedicated accounts when `Review__Enabled=true`. Leave the feature disabled unless these accounts are needed. Password rotation increments session versions; removing an account from configuration, suspending it, or disabling review access invalidates its existing JWTs. These accounts cannot be administrators and do not link to existing Google, phone or email identities. They use normal learner/tutor API authorization and real persistence, with no hidden reviewer-only demo content or bypass of document approval.

Check `https://after5tutors.in/api/config` reports `reviewerSignInEnabled: true`, then sign in with each account on the website. Under **Learner** or **Tutor**, expand **Sign in with an After5 account**. No Google login or OTP is needed. Create only fictional learner details. The tutor can access the application form; a submitted tutor application still requires normal document checks and administrator review. Do not upload fabricated identity documents.

In **Play Console > App content > App access**, choose restricted access and enter both usernames/passwords privately with these instructions:

> Open Sign in. Select Learner (or Tutor for the second account). Expand “Sign in with an After5 account”, enter the supplied username and password, and tap Sign in. These are dedicated After5 accounts; Google sign-in and SMS OTP are not required. The app currently serves Hyderabad. Tutor discovery and learner tuition requests use the learner account; tutor onboarding uses the tutor account. Account access does not bypass tutor document approval.

Before submitting, verify the accounts can reach every restricted feature in the actual submitted build. If reviewing tutor acceptance/messaging requires an approved profile and a lesson request, prepare that through the normal admin process with authorised test data; do not claim unrestricted access until it is available.

To revoke reviewer access:

```bash
az webapp config appsettings set -g rg-after5-dev -n after5-dev-3q4it6kx3g5q2 \
  --settings Review__Enabled=false --output none
```

Do not revoke it while Google is reviewing the app or an update.

Google ID SDK 1.2.0 is pinned for compatibility with the current Capacitor 8 / Android Gradle Plugin 8.13 lint toolchain. SDK 1.2.1 uses newer Kotlin metadata than that toolchain can analyse.

## 4. Build and sign Android

```bash
npm ci
VITE_API_BASE_URL=https://after5tutors.in npm run android:sync
cd android
./gradlew bundleRelease
```

This repository does **not** contain an upload keystore or signing passwords. The default Gradle release bundle is unsigned and **cannot be uploaded as a finished Play release**. Use Android Studio **Build > Generate Signed App Bundle / APK > Android App Bundle** with your upload key; save the key and passwords privately. If this is the first upload, create and back up an upload key there and follow Play App Signing enrollment. Keep using that upload key for future releases. Never commit a keystore, password or secret properties file. `versionCode` must increase for each uploaded release; the initial value is 1.

Run **Build After5 Android package** for a reproducible debug APK and unsigned release AAB. The debug APK is for technical checks and has the `.preview` package. Only upload a separately signed release AAB for `in.after5.tutors`.

A device check is still required after registering the Android certificate: install the signed build, sign in as learner/tutor, cancel/retry sign-in, sign out, and verify an unauthorised account cannot sign in as administrator. Compilation and API tests cannot substitute for Google Play Services/device OAuth validation.

## Remaining Play requirements

Privacy policy and account-deletion flow, accurate Data safety and target audience declarations, store icon/feature graphic/screenshots, signed AAB upload, and internal testing still need completion. Publish the required closed test only after those steps. Recruit at least 12 opted-in testers for 14 continuous days before applying for production access; passing that requirement does not itself publish the app. Do not mark the app live based on a successful Azure deployment.

## Reference documentation

- [Android Credential Manager Google sign-in](https://developer.android.com/identity/sign-in/credential-manager-siwg-implementation)
- [Google Play reviewer sign-in requirements](https://support.google.com/googleplay/android-developer/answer/15748846)
- [Personal developer account closed testing requirements](https://support.google.com/googleplay/android-developer/answer/14151465)
