# Signed fork previews

Fork previews use a dedicated persistent RSA-3072 release signing identity. The public certificate is in `preview-signing.pem`; the private keystore and its passwords are **not** stored in git or release assets. GitHub Actions reads the four `PREVIEW_KEYSTORE_*` / `PREVIEW_KEY_*` repository secrets and fails if signing is unavailable. It never falls back to a debug key.

The APK build checks its signature, signing-certificate SHA-256 fingerprint, package name, version, and `debuggable=false` before publishing. A SHA-256 checksum file is published next to the APK.

Changing from the old debug-signed preview to this signing identity requires uninstalling the old **preview app** once. Subsequent builds with this key can update the signed preview in place. The upstream/main application uses a different package and is unaffected.

The private backup on the owner's development machine is under `~/.local/share/gheychiapp-signing/` with owner-only permissions. Keep that directory and the GitHub secrets backed up securely: losing the key prevents signing compatible future updates. Do not share its contents in issues, PRs, or chat.

## Play Protect

Signing establishes the app's identity and update continuity; it is not an allowlist for Play Protect. An unknown-app scan prompt can still occur for a newly distributed APK. The app legitimately needs SMS permissions because it is a full default SMS handler; hiding these permissions or disabling Play Protect would not be a suitable fix.

If Google incorrectly classifies a specific release, use the developer guidance and appeal process for the exact signed APK. Android Developer Console also supports identity/package verification for distribution outside Google Play; that account process requires the developer's own details and is separate from publishing in the Play Store.

- https://developers.google.com/android/play-protect/warning-dev-guidance
- https://developer.android.com/studio/publish/app-signing
- https://developer.android.com/developer-verification
