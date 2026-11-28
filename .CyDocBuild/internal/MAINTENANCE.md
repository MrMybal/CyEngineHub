# Documentation maintenance (not reader content)

The human manual is exclusively `../manual/en` and `../manual/fr`. Keep audits,
release histories and AI/build instructions here, never in those content roots.
Existing engineering notes elsewhere in the repository are deliberately not
auto-imported. `Documentation/DocAI.md` is CyDoc's separate generated AI sidecar.

CyDoc 0.2.0 is locked to Git revision
`9837f815cdaa67e3206f68e15d04f4700f040dbf`. Its documented distribution is a
locally built `npm pack` archive, installed with the application's lockfile.
No registry package named cydoc is assumed. `.cache` and `node_modules` are local
build dependencies; neither is distributed. The optional Three.js peer is absent
from the application's documentation install and reader. The dependency checkout's
development/demo build uses its own lockfile, separately from the installed package.

From the application root:

```powershell
./.CyDocBuild/build.ps1
./.CyDocBuild/build.ps1 -Check
node .CyDocBuild/verify.mjs
npm test --prefix .CyDocBuild
npm run test:browser --prefix .CyDocBuild
node .CyDocBuild/prepare-pages.mjs
```

`-Check` regenerates the export; it is not read-only. The generator owns and replaces
only the explicitly validated `Documentation/` output. Edit sources and regenerate,
never repair generated scripts/manifests. SDK annotations are extracted from exactly
two allowlisted C# files copied to `.cache/sdk`; apiIndex emits documented symbols
and lexical imports, never implementations. XML doc comments are not a C# parser.

The public-API embedding uses the current unmodified reader/modules and local
asset providers, with an application CSP, dark/amber default and retained position
storage. It does not reintroduce removed CyDoc sidebar cards or license badges.
Image and gallery are selected for three actual application captures. Nine paired
workflows compile to SVG without graph; no video, GIF or mesh content is required.

CyDoc 0.2.0 adds section-aware search, learning paths, breadcrumbs, reading mode
and in-window diagram enlargement/text alternatives. The embedding API and local
asset loader still match the installed public declarations. Reader CSS leaves page
descriptions visible and uses the library's SVG text metrics. Keep diagrams static:
these workflows need no node exploration, so the graph module remains disabled.

The first-session, project and installation tutorials use steps with expected
results and failure links. Troubleshooting pairs each symptom with a remedy and a
success check in expandable sections that remain readable on narrow screens.
Comparison tables scroll within the article when needed. Explicit previous/next
links choose learning paths independently of sidebar order. Troubleshooting is a
child of Welcome; Conversion is a sibling of
Installation under Library, because preparation and installation are separate tasks.
The 25 existing chapter IDs, API IDs, media IDs, aliases and old anchors remain
public. `tests/public-addresses.json` records their pre-migration contract.

The pinned upstream references are `ai/README.md`, `ai/UPDATE.md`,
`ai/INTEGRATION.md`, `ai/AUTHORING.md` and `ai/API.md` at the revision above.
Application-specific assistant instructions are authored in `internal/DocAI.md`
and appended to the generated sidecar, outside reader content and search.

`test:browser` uses a hidden headless Chrome/Edge process, a separate disposable
profile and the actual `file://` export with networking disabled. Set
`CYDOC_BROWSER` to select another Chromium executable. It exercises both locales,
search, paths, section/media links, image/gallery, diagrams and compact layouts;
captures/results go to `artifacts/cydoc-0.2.0-qa/`. It does not control the desktop
or prove the native application's F1 key handling. The DOM fixtures separately
check the native binding targets; platform URL tests live in Core.Tests.

Desktop copies the complete `Documentation` directory. F1/context help resolves
manifest-backed IDs through `DocumentationLocation`. Pages stages the exact export
under `.cache/pages` and uses the same generator as the application. `index.html`
is only a compatibility redirect for previously published root links; the actual
reader is `Documentation.html`. Existing page IDs and explicit anchors are stable;
old internal/reference URLs resolve to relevant current human chapters via aliases.

English/French prose, media captions and explicit anchors are paired. Bump the
original revision on semantic change and update sourceRevision only after review.
CyDoc reports extracted API references as untracked (annotations have no revision
tag), so review both annotation blocks together when changing their contract.

Do not publish without the user's request. A local update does not change the
already deployed GitHub Pages site. Do not touch actual engine installations while
testing documentation; use fictional demonstration data or a disposable help profile.
