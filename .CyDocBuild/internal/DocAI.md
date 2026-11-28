
## CyEngineHub documentation workspace

The reader dependency is CyDoc 0.2.0 at
`9837f815cdaa67e3206f68e15d04f4700f040dbf`. The application has its own version;
do not replace it with the reader version. Read the pinned package's `ai/` guides
and `.CyDocBuild/internal/MAINTENANCE.md` in the application checkout before editing.

Author paired English/French pages in `.CyDocBuild/manual/en/` and `manual/fr/`.
Keep the 25 chapter IDs, API IDs, explicit anchors, media IDs and aliases stable.
Use `previous`/`next` for learning paths, and `parent` for the topic tree. Translate
step results, failure hints and diagram descriptions as well as ordinary prose.
Update original `revision` and translated `sourceRevision` together after review.

Run `.CyDocBuild/build.ps1 -Check` and `npm test --prefix .CyDocBuild` from the
application root. The build uses a locally packed dependency and checks its
lockfile integrity; it writes the complete `Documentation/` export. Ship that
entire folder. Keep `.CyDocBuild/`, source listings and working records out of the
human manual. Images and gallery are the only optional readers; the workflows are
static SVG diagrams with enlargement and a text alternative.

Contextual help is mapped by
`src/CyEngineHub.Desktop/ViewModels/MainWindowViewModel.Documentation.cs` and
`src/CyEngineHub.Desktop/Documentation/DocumentationLocation.cs`. Preserve their
page/section/media targets and the platform-encoded local file URL. The exported
`index.html` is only a compatibility entry; new links target `Documentation.html`.

Documentation can be rebuilt locally without GitHub Actions or desktop control.
Building does not publish or update the deployed help site.
