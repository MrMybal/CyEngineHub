---
id: fab
title: Epic / Fab account and owned assets
description: Connect Epic/Fab, choose the correct variant and check asset updates.
section: Assets and libraries
parent: library
order: 9
revision: 4
kind: guide
previous: library
next: downloads
---
# Epic / Fab account and owned assets {#epic-fab-account-and-owned-assets}

Open Settings → Connections → Epic or Fab. The direct Epic/Fab session supplies the owned library and native downloads. It is distinct from a website session used by a browser connector.

## Sign in {#sign-in}

Use Sign in inside CyEngineHub to open the official Epic page. Complete login, MFA and account checks yourself. The Windows WebView2 Evergreen Runtime is required for embedded browsing; its loader is bundled, not the full browser runtime.

If the runtime is absent or SSO rejects embedded browsing, expand manual mode, open Epic in your external browser, and paste the requested official response/code into the connection field. Do not put it in notes, logs or screenshots. Cancel closes the pending login. A disabled connector and an expired session are different problems.

Passwords are not saved by the hub. Its direct session uses Windows secure storage; browser profiles are separate from your personal browser. No account checks, TLS warnings or vendor restrictions are bypassed. Reconnect when the provider expires/refuses the session.

## Download the intended variant {#download-the-intended-variant}

Before confirming **Supprimer toutes** (Delete all), review the number of copies and their paths. Switching products or refreshing the version list closes the confirmation. A missing or mismatched manifest in an existing folder blocks the entire batch.

Refresh My Library, open a product, and inspect versions and platforms. Choose the exact Windows/source variant needed by the target, not an unrelated Mac variant with the same name. Native local reuse depends on matching asset/artifact identity and usable files, not just the title. If the expected local version is absent, inspect its recorded path and variant before allowing another transfer.

## Check asset updates {#check-asset-updates}

Refresh or use the downloaded-pack update check. The hub compares supplier distribution metadata/manifests for already downloaded native packs; checking alone does not download asset chunks or modify installed projects. A changed content fingerprint can indicate an update even if a supplier reused a build label. Missing baseline, removed artifacts or unavailable metadata must be shown as unverifiable, not current.

Download updated versions explicitly. They are stored alongside old versions; existing project installations and local derivatives are not silently replaced. See [downloads](doc:downloads), [installation](doc:install) and [troubleshooting](doc:troubleshooting).
