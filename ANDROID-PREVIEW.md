# After5 Android preview

This test-only APK loads https://after5tutors.in over HTTPS. It requires internet. The website currently runs without PostgreSQL; sign-in, enrolment and messaging are unavailable. No database or SMS credentials are embedded in the APK.

The debug application is labelled **After5 Preview**, with package ID `in.after5.tutors.preview`, so it can coexist with a future production app. This is a debug-signed installation build, not a Google Play release.

## Build

Install a Java 21 **JDK** and Android SDK platform 36 / build-tools 35.0.0 (the AGP default), set `ANDROID_HOME`, then run:

```sh
./scripts/build-android-preview.sh
```

The APK is written to `android/app/build/outputs/apk/debug/app-debug.apk`.

`AFTER5_ANDROID_PREVIEW=1` enables the remote website for this preview. Normal Capacitor synchronization without that variable keeps the bundled application configuration. Do not publish a remote-preview configuration as a production release.

## Install

Download the APK to your Android device, open it from Downloads, and allow installation from that source if Android requests it. Open **After5 Preview** after installation. This app requires Android 7.0 or newer and a current Android System WebView.

The APK signature and package configuration are checked during delivery. Device execution has not been tested here. A future build signed with a different debug key may require uninstalling this preview first.
