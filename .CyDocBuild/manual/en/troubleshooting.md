---
id: troubleshooting
title: Troubleshooting and useful diagnostics
description: Identify common failures and recover without losing original data.
section: Getting started
parent: welcome
order: 23
revision: 3
kind: guide
previous:
next:
---
# Troubleshooting and useful diagnostics {#troubleshooting-and-useful-diagnostics}

Start with the exact failed task, engine/project path, selected artifact/platform and first meaningful error. Retry after correcting a cause, not by repeatedly queuing the same operation. Task phase and terminal state matter more than a lone percentage.

## Common symptoms {#common-symptoms}

Open the symptom that matches your task, apply its check, then confirm the expected result.

```details
{"title":"Missing engine or identical names","body":"**Check and remedy**\n\nCheck configured roots, refresh and inspect paths/local aliases in [Engines](doc:engines#managing-an-unreal-installation). A display rename changes neither registration nor folders.\n\n**Expected result**\n\nThe intended installation has the expected path and version."}
```

```details
{"title":"No C++ solution or initial build","body":"**Check and remedy**\n\nCheck Blueprint-only versus C++, selected engine and Visual Studio C++/SDK. Fix the first generation error before compilation: [setup guide](doc:builds#missing-solution-or-initial-build).\n\n**Expected result**\n\nProject-file generation finishes, then the Editor build succeeds. Blueprint-only does not need that starter build."}
```

```details
{"title":"A local pack downloads again","body":"**Check and remedy**\n\nCompare source/artifact identity, engine/platform and recorded path using [local reuse](doc:downloads#local-reuse-and-restart-boundaries). Restore/reimport missing files before selecting the local variant.\n\n**Expected result**\n\nThe installation plan selects the exact usable local package."}
```

```details
{"title":"Installation stays waiting","body":"**Check and remedy**\n\nInspect active tasks, overlapping destinations/source locks and disk budgets. Let the conflicting task finish or address its error; see [scheduling](doc:downloads#why-a-task-may-wait).\n\n**Expected result**\n\nThe queued task enters preparation/running after the resource becomes available."}
```

```details
{"title":"Conversion fails","body":"**Check and remedy**\n\nRead the report for unsupported classes, dependencies, adapter build IDs and external-tool errors. Supply the required tool/adapter or choose a supported route in [Conversion](doc:conversion). Force does not add conversion support.\n\n**Expected result**\n\nValidation succeeds and the target editor reopens the output with its dependencies."}
```

```details
{"title":"Web sign-in is blank or rejected","body":"**Check and remedy**\n\nCheck WebView2 and provider availability. For Epic, use the offered [manual sign-in](doc:fab#sign-in). Keep TLS and account checks enabled.\n\n**Expected result**\n\nThe relevant connection reports an authenticated session and its catalog refreshes."}
```

```details
{"title":"Product gallery has one image or a fallback description","body":"**Check and remedy**\n\nRetry richer metadata from the product sheet; see [asset inspection](doc:library#find-and-inspect-an-asset). The provider may supply only a cover.\n\n**Expected result**\n\nAvailable images load, or the limited catalog information remains explicit."}
```

```details
{"title":"Engine patch needs more space","body":"**Check and remedy**\n\nDistinguish download, temporary deltas/cache and final growth using [disk estimates](doc:engine-updates#understanding-disk-estimates). Check the running hub version and free space on the affected volume.\n\n**Expected result**\n\nThe measured plan passes its space checks. Keep journals until completion or supported recovery."}
```

```details
{"title":"Unreal Editor plugin fails to connect or load","body":"**Check and remedy**\n\nCheck exact engine build, compiler, activation, hub connection and project association in [editor setup](doc:editor-plugin#install-and-connect). After a disconnect, inspect Actions before retrying.\n\n**Expected result**\n\nThe plugin connects to the running hub and shows the intended open project."}
```

## Help, search and personal reading data {#help-reader}

```details
{"title":"Help / F1 is blank or cannot find a resource","body":"Check that `Documentation/Documentation.html` and its entire `DocData/` folder are present together. Extract the complete application archive or repair the installation; do not copy the HTML alone. If WebView2 is unavailable, use Open in browser with the same local HTML. Success means the welcome page and its gallery open without a server or connection."}
```

```details
{"title":"Search does not find a guide","body":"Clear content and code-language filters, shorten the query and confirm the manual language. A section result opens the matching heading. Use the [reading-path table](doc:welcome#choose-your-path) if you do not know the term. Success means the result opens the intended chapter or section."}
```

```details
{"title":"Bookmarks or notes disappear after closing","body":"Inspect the reader's storage warning. A browser/WebView may block or fill local storage, or a different reader profile may have been opened. Keep using the same profile and export personal data before closing a session that cannot save it. Exported JSON is a backup; the reader has no built-in import command. Success means the same profile retains a new test bookmark after reopening."}
```

## Safe recovery {#safe-recovery}

Do not delete an engine-update journal, its delta files, a plugin backup or your only derivative workspace to “unstick” a task. Close file users, preserve reports and let the supported recovery/rollback path run. If a rollback itself fails, retain the journal and original backups for investigation. Never use a blanket disk clean on Source, Content, Config or purchased assets.

## Reporting a bug {#reporting-a-bug}

Record application version, operation, selected variant, target version, task phase and a minimal reproducible sequence. Use a disposable project/asset if possible. Redact usernames, proprietary paths, account IDs, credentials, signed URLs, queue inventories and private asset names from screenshots/logs. Do not publish a purchased pack merely to reproduce the issue.

Open the [project issue tracker](https://github.com/MrMybal/CyEngineHub/issues) only when you choose to use the network. This manual itself remains offline. See [storage](doc:storage), [downloads](doc:downloads), [conversion](doc:conversion) and [builds](doc:builds).
