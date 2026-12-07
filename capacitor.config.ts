import type { CapacitorConfig } from "@capacitor/cli";
const preview = process.env.AFTER5_ANDROID_PREVIEW === "1";
const config: CapacitorConfig = {
  appId: "in.after5.tutors",
  appName: "After5",
  webDir: "dist",
  android: { allowMixedContent: false },
  server: {
    androidScheme: "https",
    ...(preview ? { url: "https://after5tutors.in", cleartext: false, errorPath: "preview-offline.html" } : {}),
  },
};
export default config;
