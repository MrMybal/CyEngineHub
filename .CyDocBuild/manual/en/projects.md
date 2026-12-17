---
id: projects
title: Create and open projects
description: Choose Blueprint or C++, select a folder and follow initial setup.
section: Engines and projects
order: 5
revision: 5
kind: guide
previous: engines
next: builds#build-a-project
---
# Create and open projects {#create-and-open-projects}

Use Projects → New project. The Unreal creator has Project & profile, Features, Plugins, INI configuration, Collections and Post-creation tabs. Creating a project is separate from creating a reusable profile.

**Goal:** create a minimal Unreal project, find its sheet and recognize when setup has finished. You need an installed Unreal engine and a writable parent folder. C++ also needs the engine-compatible Visual Studio C++ tools and Windows SDK; [check the toolchain](doc:builds#tools-and-prerequisites) first. For a first attempt, keep optional features and post-creation scripts disabled.

```image
{"id":"project-creation","src":"assets/screenshots/project-creation.png","alt":"Actual project-creation form using fictional project and engine locations.","controls":"minimal"}
```

## Required choices {#required-choices}

```steps
{"items":[{"title":"Select the type and engine","body":"Choose Unreal and Blueprint only or C++. Select the actual installed engine; use its custom name, version and path tooltip to distinguish builds.","result":"The selected engine path is the one you intend to use. Blueprint-only avoids the C++ starter build.","troubleshooting":"If the installation is absent, inspect [engine discovery](doc:engines#managing-an-unreal-installation)."},{"title":"Name the project and choose its parent folder","body":"For example, enter `HubFirstProject` and browse to an existing empty practice folder. The hub creates a project subfolder there. Choose a destination that does not already contain that project.","result":"The destination identifies a new project folder, separate from the engine installation."},{"title":"Review the composition","body":"Choose a profile and inspect its features, plugins and INI preview. Keep collections and post-creation actions optional. Read [profile precedence](doc:profiles#configuration-precedence) before combining overrides.","result":"The final choices contain only the plugins and configuration you intend to create."},{"title":"Create and follow setup","body":"Confirm creation. Inspect the new project sheet and Actions. For C++, wait for project-file generation and the initial editor build before judging the result.","result":"The project sheet opens. C++ setup exposes its generated workspace and build outcome; a `.uproject` alone does not prove completion.","troubleshooting":"Use [Missing solution or initial build](doc:builds#missing-solution-or-initial-build) and fix the first setup error before retrying."}]}
```

```diagram
{"type":"flow","title":"Project creation and initial setup","nodes":[{"id":"step-0","label":"Validate name, parent folder and exact engine","x":20,"y":20,"width":648},{"id":"step-1","label":"Write project descriptor, source/configuration and requested plugin template","x":20,"y":130,"width":648},{"id":"step-2","label":"Generate project files for C++","x":20,"y":240,"width":648},{"id":"step-3","label":"Queue initial editor build when required","x":20,"y":350,"width":648},{"id":"step-4","label":"Open the new project sheet; follow setup/build progress","x":20,"y":460,"width":648}],"edges":[{"from":"step-0","to":"step-1"},{"from":"step-1","to":"step-2"},{"from":"step-2","to":"step-3"},{"from":"step-3","to":"step-4"}],"description":"Project-file generation and the initial editor build apply to C++ projects. Check Actions before opening the finished project."}
```

## Use the engine’s default plugins {#engine-plugin-defaults}

In **Project & profile** or **Plugins**, select **Use engine defaults**. Unreal decides which plugins to load. CyEngineHub leaves both `Plugins` and `DisableEnginePluginsByDefault` out of the `.uproject` for Blueprint and C++ projects. This works even if the Standard profile requests a plugin such as `EnhancedInput` that your engine lacks.

The profile, feature packs and manual edits still supply INI settings. While this option is on, their plugin selections are ignored. Clear the checkbox to restore those selections. If you also run the built-in Create plugin script, it creates the plugin files and leaves activation to Unreal.

## If Create project is disabled {#repair-project-creation}

1. Hover over **Create project**. The tooltip names the engine and the blocking issue. If CyEngineHub is still scanning plugins, wait for the scan to finish. If it finds none, check the selected installation and click **Scan again**.
2. Hover over **Fix automatically** to review the proposed changes. For example, if the Standard profile requests `EnhancedInput` on an Unreal 4.25 installation that lacks it, the fix omits the plugin from this project. Apply the fix and check the message beside the button. **Undo fix** restores the previous choices. The saved profile and engine installation stay unchanged.
3. If a selected feature or another plugin requires the missing plugin, review **Features** and **Plugins**. Deselect the feature if you can work without it, or select an engine that provides the dependency. For an INI error, use **View INI error** to open the affected file and correct the indicated line. Resetting that file discards its manual edits.
4. Once the issue is resolved, click **Create project**. Applying a fix leaves the form open so you can check the settings first.

## After creation {#after-creation}

The project sheet opens directly. C++ setup generates project files before the initial editor build; look for the generated solution/project output and inspect Actions if generation fails. A directory containing a .uproject is not proof that the native setup completed. Keep the selected engine's compiler and Windows SDK available.

Post-creation plugin generation offers the engine's available templates, such as Blank, Content Only, Blueprint Library or editor templates. Availability depends on that engine's Plugin Browser templates; do not assume every template exists in every version. Generated C++ plugins need compilation; Content Only does not create a native module.

Opening an existing project uses its detected association. Fix a missing engine association deliberately rather than silently opening with a random version. See [profiles](doc:profiles), [builds](doc:builds), [plugins](doc:plugins) and [troubleshooting](doc:troubleshooting).
