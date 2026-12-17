---
id: install
title: Install a pack into projects
description: Select targets, variants, scripts and conflict options before installation.
section: Assets and libraries
parent: library
order: 13
revision: 4
kind: guide
previous: downloads
next: conversion
---
# Install a pack into projects {#install-a-pack-into-projects}

Installation copies/imports content into a target. Downloading only stores a library package. Conversion can prepare a different representation before installation. Select the correct operation rather than treating them as synonyms.

**Goal:** install one small trusted pack into a disposable project and verify it in the editor. Have a registered project, the matching engine, a usable local package or an entitled downloadable variant, and enough space for staging and the destination. Back up any existing project you intend to change.

## Review the installation window {#review-the-installation-window}

Search and filters preserve checked targets. If any are hidden, click **Voir la sélection** (Show selection). This clears the filters and lists checked targets first with their paths. Check the paths before installing. Force mode also requires this review and resets when you switch products.

```steps
{"items":[{"title":"Choose one target","body":"Open the product or local package sheet and choose Install/configure installation. For this first attempt, select one disposable project. Search and compatible-only filtering affect the target list.","result":"The selected target shows the expected project path and engine.","troubleshooting":"Disable compatible-only filtering to inspect hidden targets, then check their [engine association](doc:projects)."},{"title":"Match the package to the target","body":"Inspect the variant, engine version and platform. Prefer the exact usable local package when present. Read compatibility warnings before selecting a different variant.","result":"You know which local files or network download the operation will use.","troubleshooting":"If the pack would download again, compare its identity and path with [local reuse requirements](doc:downloads#local-reuse-and-restart-boundaries)."},{"title":"Review method and conflicts","body":"Choose the installation method or chain for the target. Open Configure and verify source/target engines, destination subfolder, conflict policy and any derivative option.","result":"The method matches the content type and the destination is deliberate. Review [conversion](doc:conversion) first if a bridge is required."},{"title":"Confirm and verify","body":"Choose Install into targets. Follow Actions until a terminal result, then open the project in the target editor and inspect the installed assets.","result":"The task completes and the editor loads the expected content and dependencies.","troubleshooting":"Use [Verify the result](doc:install#verify-the-result) and [Troubleshooting](doc:troubleshooting#common-symptoms) if the task waits, fails or the editor reports missing content."}]}
```

## Scripts and explicit force {#scripts-and-explicit-force}

Native content import, plugin installation, RAW import and version conversion are different methods. Chains can prepare data before a final installation; order and declared output types matter. Refresh scripts after adding a trusted local script.

The explicit force/bypass option allows attempting the selected method despite compatibility preflight warnings; it does not make unsupported serialization work, grant account access or supply missing files/tools. It does not guarantee success. Never use it as a reason to skip an independent backup or ignore the actual target shown.

Choose a conflict policy deliberately. Replacement backups and receipts apply to the workflows that support them; not every external script is transactional. Unreal live-editor imports use stricter additive behavior and will not replace existing assets. Close conflicting editor/build processes when a workflow needs exclusive access.

## Verify the result {#verify-the-result}

Undo waits until the project is free and checks the files and backups before moving them. If recovery of an Unreal project is incomplete, keep the recovery folder named in the message and compare its files with the project before continuing.

Follow Actions through preparation, import and validation. Open the linked project, reload content in the target engine and inspect dependencies/materials/Blueprints. A transfer reaching 100% is not the final installation state. Retain reports for failed or approximated conversions. See [conversion](doc:conversion), [plugins](doc:plugins) and [derivatives](doc:derivatives).
