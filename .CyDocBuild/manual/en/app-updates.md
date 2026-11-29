---
id: app-updates
title: Update CyEngineHub itself
description: Install and update the hub with CyInstaller.
section: Settings and maintenance
parent: settings
order: 22
revision: 6
kind: guide
previous: storage
next: troubleshooting
---
# Update CyEngineHub itself {#update-cyenginehub-itself}

CyEngineHub delegates updates to the CyInstaller engine shipped with its installation. Under **Settings → Advanced → Updates**, inspect the distribution source, select stable or Alpha/Beta and enable or disable startup checks. This release explicitly uses GitHub mode: the configured public repository, HTTPS and SHA-256, without an Ed25519 release signature or a signing key.

## Check and decide {#check-and-decide}

Checks run in the background. Automatic checks respect the configured interval; **Check now** requests an explicit check. Network and integrity failures never mean “up to date”. Cached and offline results are identified.

The hub displays the release notes selected by CyInstaller. **Later** or Escape closes the proposal without downloading. **Open CyInstaller** opens the engine window; choosing **Later** there also leaves the application usable. Accepting the update authorizes the engine to verify, download and install the proposed version.

Save work and finish important tasks. Once accepted, the engine requests an orderly shutdown; the hub drains its services and tasks, then the engine waits for the process to exit, applies files and relaunches the application. It does not force data loss. A healthy installation confirms startup. After repeated starts without confirmation, CyInstaller can offer the previous version.

```diagram
{"type":"flow","title":"CyInstaller application update","nodes":[{"id":"step-0","label":"CyInstaller checks the selected release channel","x":20,"y":20,"width":560},{"id":"step-1","label":"Open CyInstaller and accept the proposed update","x":20,"y":130,"width":560},{"id":"step-2","label":"The engine checks SHA-256 and downloads the payload","x":20,"y":240,"width":560},{"id":"step-3","label":"The hub exits normally; the engine applies the update","x":20,"y":350,"width":560},{"id":"step-4","label":"Relaunch and healthy confirmation, or rollback suggestion","x":20,"y":460,"width":560}],"edges":[{"from":"step-0","to":"step-1"},{"from":"step-1","to":"step-2"},{"from":"step-2","to":"step-3"},{"from":"step-3","to":"step-4"}],"description":"Accept in CyInstaller, let the hub close normally, then verify the relaunched installation. Engine patches use a separate workflow."}
```

## Retry after rollback {#retry-after-rollback}

After rollback, CyInstaller automatically skips the version you left. A `skipped` status means it is deliberately excluded from proposals. To retry it, explicitly clear the skipped versions. This advanced command clears the whole list for the selected copy; run it in that application's directory using Windows PowerShell:

```powershell
.\_cyinstall\cyinstall.exe --% config set skipped_versions "" --app mrmybal.cyenginehub
```

Then run **Check now** again.

## First installation or repair {#missing-proposal-or-unavailable-installation}

An old Inno installation first needs a trusted CyInstaller setup. Exit the old copy, back up its profile outside both program directories and choose a separate empty destination. The suggested personal directory is **CyEngineHub-CyInstaller**. Nonempty destinations are rejected.

Personal profiles retain their existing locations. Engines, projects and libraries are outside the replaced payload. Back up an old portable copy’s **Data** folder and avoid merging SQLite databases. Validate the new installation before removing old program files. If Windows startup was enabled, save it again from the new hub to update its executable path.

Damaged installations request setup or repair without falling back to the old updater. Development builds explicitly disable automatic checks. The offline setup carries its payload; websetup and online updates require an actually published release accessible without GitHub authentication. Building files does not publish them.

See [engine patches](doc:engine-updates) and [troubleshooting](doc:troubleshooting).

## Autonomous portable updates {#portable-updates}

Extract the complete `*-portable.zip` and run `CyEngineHub.Desktop.exe`. Its own updater and `_cyinstall/` travel with it; `Data` keeps settings, catalogs, cache and logs. Updates and rollback preserve this directory after a folder move, without modifying another portable copy or an installed application. `CyInstallerUpdate.exe` also opens this copy’s updater. The `*-portable-payload.zip` is for the updater, not initial extraction.

For an old portable copy, close both copies, back up its `Data` outside them, then transfer it explicitly into a separately extracted new portable whose profile is still empty. Do not merge independent SQLite databases. The old `portable.flag` remains supported.

## Previously signed local builds {#verification-mode}

The public releases through alpha.47 used Inno. A local CyInstaller copy that already adopted Ed25519 or root trust refuses an ordinary update to GitHub mode. Obtain the new setup or complete portable archive through the trusted release channel and migrate to a separate folder while preserving the original copy and data. Do not edit installed trust metadata to bypass this refusal. HTTPS and matching checksums establish repository delivery and file integrity, not an independent publisher signature.
