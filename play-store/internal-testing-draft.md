# After5 — Google Play internal testing draft

Status: developer account registration pending; no Play upload or publication has occurred. The app is currently a read-only website preview. The release bundle is unsigned until an owner-controlled upload key is configured.

## Draft listing

App name: After5

Short description: Explore personalised home tuition in Hyderabad with After5.

Full description:
After5 helps parents discover the idea of personalised, after-school learning at home. Explore the After5 experience, learn how home tuition works, and see the subjects and Hyderabad neighbourhoods planned for launch.

This internal-testing build is a preview. Tutor availability, account registration, enrolment, bookings and messaging are not operational. No lesson can be booked through this version.

Website: https://after5tutors.in/

Suggested category: Education.
Suggested audience: adult parents/guardians and tutors. Children do not register directly. Confirm the final audience declaration against the actual finished product.

## Account setup — owner action

Create the Google Play Console account using the Google account that should own After5. Choose Personal only if publishing as an individual; an organization account has different identity requirements. The owner must review Google's terms, pay the displayed registration fee, and complete identity/device verification privately.

## Before an internal upload

- Verify account access and Play Console prerequisites.
- Finalize app identity `in.after5.tutors` before its first upload.
- Create an owner-controlled upload key and retain it securely. Do not use the preview APK's debug key for the production app.
- Sign the AAB; do not attempt to upload the unsigned intermediate.
- Select Play App Signing in Console as appropriate.
- Check the installed application on a physical Android device.
- Prepare the support contact, accurate privacy policy and requested declarations from actual release behaviour. Do not claim the unimplemented tutor/booking features work.
- Add the requested testers through Play Console. Do not invite or email people without the owner's instructions.

## Public production release remains pending

The preview is not a finished marketplace. Database connectivity, OTP login, onboarding, document review, enrolment and messaging require implementation/verification before public release. New personal accounts have additional closed-testing requirements before applying for production access. Google determines account and application approval.
