---
id: welcome
title: Welcome to CyEngineHub
description: Set up your workspace and learn how to use the manual.
section: Getting started
order: 0
revision: 3
kind: guide
previous:
next: navigation
---
# Welcome to CyEngineHub {#welcome-to-cyenginehub}

CyEngineHub brings your installed engines, projects and asset libraries together in one Windows workspace. Use it to find the right engine, create a project, prepare an asset package and follow its installation. Unreal Engine has the most complete integration; the other engine providers and marketplace connectors have their own supported operations.

This manual covers the application's Alpha features. It ships with the application: reading, searching, diagrams and illustrations work without an account or network connection. Acquiring engines or assets still requires the provider's service, your account and the appropriate rights.

## First session {#first-session}

**Goal:** identify one installed engine and one project before starting a transfer or installation. Have the engine/project folders available; a marketplace account is optional for this first session.

```steps
{"items":[{"title":"Choose the folders to discover","body":"Open Settings (Paramètres) and configure the engine providers and project locations you use. Select known folders rather than a whole drive.","result":"The configured roots point to your actual engine and project folders.","troubleshooting":"If you have no engine yet, review the [engine chapter](doc:engines) before continuing."},{"title":"Inspect the detected engine","body":"Refresh Engines, open one installation and check its path, exact version and local display name.","result":"You can distinguish this installation from any other build with the same version.","troubleshooting":"For an absent installation or duplicate names, use [common symptoms](doc:troubleshooting#common-symptoms)."},{"title":"Open or create a project","body":"Refresh Projects and inspect a project's engine association, or follow [Create and open projects](doc:projects#required-choices) in a new folder.","result":"The project sheet points to the intended project and installed engine. C++ setup may still be running in Actions.","troubleshooting":"Check [project setup](doc:builds#missing-solution-or-initial-build) if generation or the initial build fails."}]}
```

For asset work, connect only the marketplace you need and configure its download folder, libraries, quota and compression first. Then try a small trusted pack in a disposable project using the [installation guide](doc:install).

```diagram
{"type":"flow","title":"From workspace setup to a verified installation","nodes":[{"id":"step-0","label":"Configure known engine and project locations","x":20,"y":20,"width":512},{"id":"step-1","label":"Review detected installations and associations","x":20,"y":130,"width":512},{"id":"step-2","label":"Choose an exact pack variant or a local source","x":20,"y":240,"width":512},{"id":"step-3","label":"Review destination, script and options","x":20,"y":350,"width":512},{"id":"step-4","label":"Confirm, monitor the task, then verify in the target editor","x":20,"y":460,"width":512}],"edges":[{"from":"step-0","to":"step-1"},{"from":"step-1","to":"step-2"},{"from":"step-2","to":"step-3"},{"from":"step-3","to":"step-4"}],"description":"Start with known folders; asset selection and installation are later tasks, once the engine and project are identified."}
```

## How this manual works {#how-this-manual-works}

Help / F1 opens the bundled CyDoc reader in its own window from a local file URL. F1 targets the current application screen. Choose English or Français in the toolbar; English is the default and help language is independent of the partially translated application UI. The help window's Back and Forward buttons follow visited articles. The Previous and Next links below an article follow its learning path. Return to app closes help without changing the application screen. If WebView2 is unavailable, Open in browser opens the same offline files in your installed browser.

Use an image's expand control to enlarge it inside the window; use the wheel to zoom, drag to pan, and Reset view to reset. The minimal image toolbar also exposes annotation controls. Diagrams offer Enlarge diagram and a collapsible text description of their elements and connections. Escape dismisses the enlargement, search or menu without closing the manual. Screenshots use fictional data and show French application labels; the selected manual language supplies the captions.

Search from the header field or press Ctrl+K. Results can lead directly to a matching section; clear content/code-language filters if they hide the guide you need. Expand a sidebar topic to see its subpages. The breadcrumb shows the current topic's parents, independently of the learning path. Hover or focus a title for its full name and description. Reading mode hides desktop navigation; on a narrow screen, the page outline appears above the article. Six reader themes are available independently of the application's theme.

My space contains your private bookmarks and notes. The reader remembers positions during navigation and reopening when local storage is available. If storage is blocked or full, personal data lasts for the current session; export it before closing.

```gallery
{"id":"workspace-gallery","title":"Choose the workspace for your task","controls":"minimal","items":[{"type":"image","src":"assets/screenshots/engines.png","alt":"Engine catalog: distinguish installations by their local label and path.","title":"Engine installations","description":"Use the engine catalog to choose the exact official or source installation."},{"type":"image","src":"assets/screenshots/project-creation.png","alt":"Project creation: choose the engine, project type and parent folder.","title":"Create a project","description":"Check the project type and destination before confirming creation."},{"type":"image","src":"assets/screenshots/source-conversion.png","alt":"Source conversion: select a converter and inspect target-engine options.","title":"Convert source assets","description":"Prepare a derivative without changing the supplier's original files."}]}
```

## Choose a reading path {#choose-your-path}

| Your goal | Start here | Continue with |
| --- | --- | --- |
| Understand the workspace | [Navigation](doc:navigation) | [Engines](doc:engines) → [Projects](doc:projects) → [Builds](doc:builds) |
| Install an owned pack | [Library](doc:library) | [Fab](doc:fab) or [another marketplace](doc:connectors) → [Downloads](doc:downloads) → [Installation](doc:install) |
| Prepare assets for another engine version | [Conversion](doc:conversion) | [Local derivatives](doc:derivatives) |
| Configure or maintain the hub | [Settings](doc:settings) | [Storage](doc:storage) → [Application updates](doc:app-updates) |
| Recover from a failed operation | [Troubleshooting](doc:troubleshooting#common-symptoms) | Follow the guide linked to your symptom |
| Extend the hub | [Extensions and SDK](doc:extensions-sdk) | Public API references under that topic |

## Before making changes {#before-making-changes}

Keep independent backups or source control. A successful file operation does not prove that every shader, Blueprint or plugin behaves identically in a different engine. Review warnings and reports. An enabled connector is not the same as an authenticated account. A local development build is not necessarily published on GitHub.

Continue with [navigation](doc:navigation), [project creation](doc:projects), or [installing a pack](doc:install). If a step fails, use [troubleshooting](doc:troubleshooting).
