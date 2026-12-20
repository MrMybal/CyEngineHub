# Changelog

## [2.0.0-alpha.51] - 2026-12-20
<!-- cyinstaller: severity=recommended -->

- Move the desktop application to CyUI and SDL3. Restore the main window by double-clicking its Windows tray icon.
- Queue changes for multiple Unreal installations, share download slots with marketplace transfers and speed up local patch verification.
- Recognize Epic installs from matching manifests and check Epic revisions and tracked Git branches at startup.
- Filter stale storage and toolchain records. Show library usage and quotas per folder.
- Keep the highest resolution per gallery image, improve thumbnail caching and clarify engine component and cross-compilation screens.

## [2.0.0-alpha.50] - 2026-12-17
<!-- cyinstaller: severity=recommended -->

- Store new marketplace downloads in plain folders by default. Keep existing preferences and offer five ZIP options per source.
- Show the selected format before downloading. Improve tab contrast, keyboard focus, status colours and the layout of narrow windows.
- Check stored Fab variants before removal or reuse. Resume interrupted downloads more reliably and flag hidden installation targets.
- Preserve newer file edits during import recovery and improve Unreal project creation and engine detection.

## [2.0.0-alpha.49] - 2026-12-05
<!-- cyinstaller: severity=recommended -->

- CyMCPSDK 0.8.0 with on-demand tool discovery, category counts, native result grep and private paginated resources.
- Enable embedded Code Mode and the lazy documentation index by default, with explicit opt-out; preserve legacy calls, access profiles and cooperative cancellation.
- Optional shared CyInsightLib 0.1.1 application capture with static trace names and no application payloads.

## [2.0.0-alpha.48] - 2026-11-29
<!-- cyinstaller: severity=recommended -->

### Added
- Complete managed Windows portable archives, with their own local updater and preserved Data folder after a move, update or rollback.
- CyDoc 0.2.0 bilingual manual with guided reading paths, section search, tutorial outcomes and accessible enlarged diagrams.

### Changed
- Repacked the same validated alpha.48 binaries with the normal CyEngineHub installation folder and shortcut names, retaining custom-directory selection and existing installation paths.
- Installation and application updates now use CyInstaller's explicit GitHub verification mode: HTTPS and SHA-256, without an Ed25519 release signature or a signing key.
- Updated the CyInstaller engine to the published v0.1.0 build at 410d520 and retained the permanent application ID and existing profile paths.
- Includes CyUI 1.3.0 and CyMCPSDK 0.7.5 integration improvements.

### Fixed
- Windows update sessions follow CyInstaller's verified GUI relay, keeping normal shutdown active after its launcher exits.
- Preserve Avalonia's hidden dispatcher windows during updater close so pending settings and service cleanup finish normally.
- MCP stdio replies no longer wait for stdin EOF; moved portable copies keep independent application instances.

### Migration
- Older Inno installations need the new offline setup in a separate empty folder. Existing portable users should extract the complete new portable archive separately and explicitly transfer their Data folder while both copies are closed.
- An installation already configured for Ed25519 or root trust refuses a GitHub-only ordinary update. Use a trusted new setup or portable archive in a separate folder and preserve the original data and copy until verified.

## [2.0.0-alpha.47] - 2026-11-26
<!-- cyinstaller: severity=recommended -->

### Added
- Installation et mises à jour signées par CyInstaller, avec confirmation du démarrage et retour arrière.
- Découverte MCP locale avec CyMCPSDK 0.7.5 (35d2d4f).

### Changed
- Les profils et les données CyEngineHub existants sont conservés.
