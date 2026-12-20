[CmdletBinding()]
param(
    [string]$CyInstaller = $env:CYINSTALLER_CLI,
    [string]$PreviousUpdateManifest,
    [string]$AppVersion,
    [string]$Changelog,
    [string]$ReleaseNotesRoot,
    [string]$OutputRoot,
    [Parameter(Mandatory = $true)][string]$NativeAdapterRoot,
    [string]$EditorPluginRoot,
    [switch]$SkipTests,
    [switch]$PackageOnly
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
if (-not $OutputRoot) { $OutputRoot = Join-Path $repoRoot ('artifacts\release-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) }
$OutputRoot = [IO.Path]::GetFullPath($OutputRoot)
if ((Test-Path -LiteralPath $OutputRoot) -and -not $PackageOnly) { throw "Use a new output directory: $OutputRoot" }
if (!$CyInstaller) { $CyInstaller = Join-Path $repoRoot 'artifacts/release-tools/cyinstaller-410d520/engine/cyinstall.exe' }
$CyInstaller = (Resolve-Path -LiteralPath $CyInstaller).Path
$engineLock = Get-Content -LiteralPath (Join-Path $repoRoot '.cyinstaller/engine.lock.json') -Raw | ConvertFrom-Json
$applicationManifest = Get-Content -LiteralPath (Join-Path $repoRoot '.cyinstaller/cyinstaller.json') -Raw | ConvertFrom-Json
if ($applicationManifest.signing.mode -ne 'github') { throw 'This distribution requires explicit GitHub verification mode.' }
if ($applicationManifest.app.name -ne 'CyEngineHub' -or
    $applicationManifest.install.default_dir.user -ne '{programs}/CyEngineHub' -or
    $applicationManifest.install.allow_custom_dir -ne $true) {
    throw 'Keep the product name and per-user default folder CyEngineHub, with a custom installation directory allowed.'
}
if ((Get-FileHash -LiteralPath $CyInstaller -Algorithm SHA256).Hash -ne $engineLock.cli_sha256 -or
    (Get-FileHash -LiteralPath (Join-Path (Split-Path $CyInstaller) 'cyinstall-ui.exe') -Algorithm SHA256).Hash -ne $engineLock.ui_sha256) { throw 'CyInstaller binaries do not match the audited engine lock.' }
[xml]$props = Get-Content -LiteralPath (Join-Path $repoRoot 'Directory.Build.props') -Raw
$version = if ($AppVersion) { $AppVersion } else { [string]$props.Project.PropertyGroup.Version }
if ($version -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$') { throw 'Invalid release version.' }
if (!$Changelog) { $Changelog = Join-Path $repoRoot 'CHANGELOG.md' }
if (!$ReleaseNotesRoot) { $ReleaseNotesRoot = Join-Path $repoRoot 'docs/releases' }
$fileVersion = if ($version -match '^(\d+\.\d+\.\d+)(?:-[a-zA-Z]+\.(\d+))?$') { $Matches[1] + '.' + $(if ($Matches[2]) { $Matches[2] } else { '0' }) } else { [string]$props.Project.PropertyGroup.FileVersion }
$appStage = Join-Path $OutputRoot 'app'
$assets = Join-Path $OutputRoot 'assets'
if ($PackageOnly) {
    if (!(Test-Path -LiteralPath (Join-Path $appStage 'CyEngineHub.Desktop.exe')) -or (Test-Path -LiteralPath $assets)) { throw 'PackageOnly requires a compiled staging folder and no existing assets folder.' }
} else { New-Item -ItemType Directory -Path $appStage | Out-Null }

function Invoke-DotNet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed with exit code $LASTEXITCODE" }
}

Push-Location $repoRoot
try {
    if (-not $PackageOnly) {
    if (-not $SkipTests) { Invoke-DotNet @('test', 'CyEngineHub.sln', '-c', 'Release', '--nologo') }
    & (Join-Path $repoRoot 'tools/ui/build-cyui-native.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'Native build and contract verification failed.' }
    $publishArguments = @('-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
        '-p:RuntimeFrameworkVersion=8.0.30', "-p:Version=$version", "-p:FileVersion=$fileVersion", '-p:CyInstallerDevelopmentBuild=false',
        "-p:PathMap=$repoRoot=/_/CyEngineHub", '-p:ContinuousIntegrationBuild=true',
        '-p:PublishSingleFile=false', '-p:PublishTrimmed=false', '-p:SkipBuildCyUiNative=true', '-p:DebugType=None',
        '-p:DebugSymbols=false', '-p:SkipBuiltInExtensionCopy=true', '--nologo')
    Invoke-DotNet (@('publish', 'src/CyEngineHub.Desktop/CyEngineHub.Desktop.csproj') + $publishArguments + @('-o', $appStage))
    Invoke-DotNet (@('publish', 'src/CyEngineHub.Mcp/CyEngineHub.Mcp.csproj') + $publishArguments + @('-o', (Join-Path $appStage 'Mcp')))
    Invoke-DotNet (@('publish', 'src/CyEngineHub.AssetBridge.Tool/CyEngineHub.AssetBridge.Tool.csproj') + $publishArguments + @('-o', (Join-Path $appStage 'Extensions\cyenginehub.asset-bridge\tools')))
    Invoke-DotNet (@('publish', 'src/CyEngineHub.VersionBridge.Tool/CyEngineHub.VersionBridge.Tool.csproj') + $publishArguments + @('-o', (Join-Path $appStage 'Extensions\cyenginehub.unreal-version-bridge\mcp\tools')))

    # Some native NuGet packages supply symbols even when DebugSymbols=false.
    foreach ($symbols in Get-ChildItem -LiteralPath $appStage -Filter '*.pdb' -Recurse -File) {
        $resolved = [IO.Path]::GetFullPath($symbols.FullName)
        if (-not $resolved.StartsWith($appStage + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw 'Symbol file is outside the generated staging directory.'
        }
        Remove-Item -LiteralPath $resolved
    }
    # Executable project references may contribute orphan hosts at the app root;
    # the real tools live in their own self-contained folders above.
    foreach ($toolName in @('CyEngineHub.Updater', 'CyEngineHub.AssetBridge.Tool', 'CyEngineHub.Mcp', 'CyEngineHub.VersionBridge.Tool')) {
        foreach ($extension in @('.exe', '.deps.json', '.runtimeconfig.json')) {
            $orphan = Join-Path $appStage ($toolName + $extension)
            if (Test-Path -LiteralPath $orphan -PathType Leaf) { Remove-Item -LiteralPath $orphan }
        }
    }

    $extensionsRoot = Join-Path $repoRoot 'extensions\builtin'
    foreach ($file in Get-ChildItem -LiteralPath $extensionsRoot -Recurse -File) {
        # Copy extension manifests/scripts, never local bytecode or test outputs.
        if ($file.Name -ne 'LICENSE' -and $file.Extension -notin @('.json', '.py', '.uplugin', '.cs', '.cpp', '.h', '.hpp', '.inl', '.md', '.ps1', '.txt', '.whl')) { continue }
        $extensionPrefix = $extensionsRoot.TrimEnd('\') + '\'
        if (!$file.FullName.StartsWith($extensionPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Extension file escaped its source root.' }
        $relative = $file.FullName.Substring($extensionPrefix.Length)
        $destination = Join-Path (Join-Path $appStage 'Extensions') $relative
        New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destination
    }
    New-Item -ItemType Directory -Path (Join-Path $appStage 'UnrealPlugin') -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $repoRoot 'extensions/unreal/CyEngineHub') -Destination (Join-Path $appStage 'UnrealPlugin/CyEngineHub') -Recurse
    Copy-Item -LiteralPath (Join-Path $repoRoot 'README.md'), (Join-Path $repoRoot 'README.fr.md'), (Join-Path $repoRoot 'LICENSE'), (Join-Path $repoRoot 'LICENSING.md'), (Join-Path $repoRoot 'THIRD_PARTY_NOTICES.md') -Destination $appStage
    Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENCES') -Destination $appStage -Recurse -Force
    foreach ($note in @("v$version.md", "v$version.en.md")) {
        Copy-Item -LiteralPath (Join-Path $ReleaseNotesRoot $note) -Destination (Join-Path $appStage "docs/releases/$note")
    }
    # Keep the notices supplied by NuGet authors alongside the bundled runtime.
    $licenseRoot = Join-Path $appStage 'Licenses'
    New-Item -ItemType Directory -Path $licenseRoot | Out-Null
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'MIT.txt') -Destination $licenseRoot
    $packageAssets = Get-Content -LiteralPath 'src/CyEngineHub.Desktop/obj/project.assets.json' -Raw | ConvertFrom-Json
    $packageRoots = @($packageAssets.packageFolders.PSObject.Properties.Name)
    $notices = [Collections.Generic.List[string]]::new()
    foreach ($library in $packageAssets.libraries.PSObject.Properties) {
        if ($library.Value.type -ne 'package') { continue }
        foreach ($packageRoot in $packageRoots) {
            $directory = Join-Path $packageRoot $library.Value.path
            if (-not (Test-Path -LiteralPath $directory)) { continue }
            $destination = Join-Path $licenseRoot ($library.Name.Replace('/', '-'))
            New-Item -ItemType Directory -Path $destination -Force | Out-Null
            # Nuspec metadata preserves copyright, authors and the license expression
            # even for packages that don't ship a separate license text.
            Get-ChildItem -LiteralPath $directory -Filter '*.nuspec' -File | Copy-Item -Destination $destination
            $files = @(Get-ChildItem -LiteralPath $directory -File | Where-Object { $_.Name -match '(?i)license|notice|copying|copyright' })
            if ($files.Count -gt 0) {
                New-Item -ItemType Directory -Path $destination -Force | Out-Null
                $files | Copy-Item -Destination $destination
            }
            $notices.Add("$($library.Name) - https://www.nuget.org/packages/$($library.Name)")
            break
        }
    }
    [IO.File]::WriteAllLines((Join-Path $licenseRoot 'packages.txt'), $notices)
    foreach ($packageRoot in $packageRoots) {
        $runtimeRoot = Join-Path $packageRoot 'microsoft.netcore.app.runtime.win-x64'
        if (-not (Test-Path -LiteralPath $runtimeRoot)) { continue }
        $runtimeVersion = (Get-Content -LiteralPath (Join-Path $appStage 'CyEngineHub.Desktop.runtimeconfig.json') -Raw |
            ConvertFrom-Json).runtimeOptions.includedFrameworks | Where-Object name -eq 'Microsoft.NETCore.App'
        $runtimeDirectory = Join-Path $runtimeRoot $runtimeVersion.version
        if (Test-Path -LiteralPath $runtimeDirectory) {
            $destination = Join-Path $licenseRoot ('Microsoft.NETCore.App-' + $runtimeVersion.version)
            New-Item -ItemType Directory -Path $destination -Force | Out-Null
            Get-ChildItem -LiteralPath $runtimeDirectory -File | Where-Object { $_.Name -match '(?i)license|notice' } |
                Copy-Item -Destination $destination
        }
    }

    }
    # Only audited runtime files, never native build projects, intermediates or symbols.
    $adapterLock = Get-Content -LiteralPath (Join-Path $repoRoot '.cyinstaller/native-adapters.lock.json') -Raw | ConvertFrom-Json
    foreach ($nativeVersion in @('5.3', '5.5', '5.6', '5.7')) {
        $nativeDestination = Join-Path $appStage "Extensions/cyenginehub.unreal-version-bridge/native-binaries/UE_$nativeVersion"
        foreach ($relative in @('CyHubNativeBridge.uplugin', 'Binaries/Win64/UnrealEditor-CyHubNativeBridge.dll', 'Binaries/Win64/UnrealEditor.modules')) {
            $source = Join-Path (Join-Path $NativeAdapterRoot "UE_$nativeVersion") $relative
            if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing native adapter runtime file for UE $nativeVersion" }
            $lockedPath = "UE_$nativeVersion/" + $relative
            $expectedHash = $adapterLock.files.PSObject.Properties[$lockedPath].Value
            if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $expectedHash) { throw "Native adapter does not match the audited lock: $lockedPath" }
            $destination = Join-Path (Join-Path $appStage "Extensions/cyenginehub.unreal-version-bridge/native-binaries/UE_$nativeVersion") $relative
            New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
            Copy-Item -LiteralPath $source -Destination $destination
        }
        # Use the canonical notices, including when reusing an older audited DLL.
        foreach ($notice in @('LICENSE', 'NOTICE.md')) {
            Copy-Item -LiteralPath (Join-Path $repoRoot "extensions/builtin/cyenginehub.unreal-version-bridge/native-source/CyHubNativeBridge/$notice") -Destination $nativeDestination
        }
    }

    $desktopMetadata = (Get-Item -LiteralPath (Join-Path $appStage 'CyEngineHub.Desktop.exe')).VersionInfo
    if ($desktopMetadata.ProductVersion.Split('+')[0] -ne $version -or $desktopMetadata.FileVersion -ne $fileVersion) { throw 'Compiled application version does not match the release.' }
    # A packaging retry may follow documentation corrections; always take the
    # verified export and the current notices, without recompiling the binaries.
    Copy-Item -LiteralPath (Join-Path $repoRoot 'Documentation') -Destination $appStage -Recurse -Force
    foreach ($relative in @('README.md', 'README.fr.md', 'LICENSE', 'LICENSING.md', 'THIRD_PARTY_NOTICES.md')) {
        Copy-Item -LiteralPath (Join-Path $repoRoot $relative) -Destination (Join-Path $appStage $relative) -Force
    }
    foreach ($packagedDoc in Get-ChildItem -LiteralPath (Join-Path $appStage 'docs') -Filter '*.md' -Recurse -File) {
        $docRelative = $packagedDoc.FullName.Substring($appStage.Length + 1)
        $sourceDoc = Join-Path $repoRoot $docRelative
        if (Test-Path -LiteralPath $sourceDoc) { Copy-Item -LiteralPath $sourceDoc -Destination $packagedDoc.FullName -Force }
    }
    foreach ($note in @("v$version.md", "v$version.en.md")) {
        Copy-Item -LiteralPath (Join-Path $ReleaseNotesRoot $note) -Destination (Join-Path $appStage "docs/releases/$note") -Force
    }
    # Also validate reused staging directories before sending them to CyInstaller.
    if ((Get-ChildItem -LiteralPath $appStage -File -Recurse -Filter 'Avalonia*.dll') -or
        (Select-String -LiteralPath (Join-Path $appStage 'CyEngineHub.Desktop.deps.json') -Pattern '"Avalonia[./]' -Quiet)) {
        throw 'Unexpected Avalonia dependency in the SDL3 package. Publish into a fresh staging directory.'
    }
    $required = @('LICENSE', 'LICENSING.md', 'THIRD_PARTY_NOTICES.md',
        'Documentation/Documentation.html', 'Documentation/DocAI.md',
        'Documentation/DocData/manifest.json', 'Documentation/DocData/data.js',
        'Documentation/DocData/viewer.js', 'Documentation/DocData/viewer.css',
        'Documentation/DocData/app-reader.css', 'Documentation/DocData/media-image.js',
        'Documentation/DocData/media-gallery.js', 'Documentation/DocData/translation-report.json',
        'Documentation/DocData/CYDOC-LICENSE.txt', 'Documentation/DocData/CYENGINEHUB-LICENSE.txt',
        'SDL3.dll', 'SDL3-CS.dll', 'LICENCES/SDL3/LICENSE.txt', 'LICENCES/SDL3-CS/LICENSE.txt',
        'cimgui.dll', 'Hexa.NET.ImGui.dll', 'LICENCES/CyUI/LICENSE',
        'LICENCES/CyUI/Lexilla.txt', 'LICENCES/DearImGui/LICENSE.txt',
        'LICENCES/cimgui/LICENSE', 'LICENCES/Hexa.NET.ImGui/LICENSE.txt',
        'UnrealPlugin\CyEngineHub\LICENSE', 'UnrealPlugin\CyEngineHub\NOTICE.md',
        'Extensions\cyenginehub.unreal-version-bridge\native-source\CyHubNativeBridge\LICENSE',
        'CyEngineHub.Desktop.exe', 'coreclr.dll', 'UnrealPlugin\CyEngineHub\CyEngineHub.uplugin',
        'Mcp\CyEngineHub.Mcp.exe', 'Mcp\coreclr.dll',
        'Extensions\cyenginehub.asset-bridge\tools\CyEngineHub.AssetBridge.Tool.exe',
        'Extensions\cyenginehub.unreal-version-bridge\mcp\tools\CyEngineHub.VersionBridge.Tool.exe',
        'Extensions\cyenginehub.unreal-version-bridge\mcp\tools\coreclr.dll',
        'Extensions\cyenginehub.unreal-version-bridge\mcp\operations.json',
        'LICENCES\CyMCPSDK\LICENSE', 'LICENCES\CyMCPSDK\THIRD_PARTY_NOTICES.md',
        'LICENCES\CyMCPSDK\REVISION.txt', 'LICENCES\CyMCPSDK\nlohmann-LICENSE.txt',
        'LICENCES\CyMCPSDK\httplib-LICENSE.txt', 'LICENCES\CyMCPSDK\picosha2-LICENSE.txt',
        'LICENCES\CyMCPSDK\curl-COPYING.txt',
        'Extensions\cyenginehub.unreal-version-bridge\scripts\source-export.py',
        'Extensions\cyenginehub.unreal-relocated-install\scripts\relocate-pack.py',
        'Extensions\cyenginehub.marketplace-kitbash3d\extension.json',
        'Extensions\cyenginehub.marketplace-itchio\extension.json',
        'Extensions\cyenginehub.marketplace-blendkit\extension.json',
        'Extensions\cyenginehub.marketplace-artstation\extension.json',
        'Extensions\cyenginehub.marketplace-gumroad\extension.json',
        'Extensions\cyenginehub.marketplace-cgtrader\extension.json',
        'Extensions\cyenginehub.source-converters\extension.json',
        'Extensions\cyenginehub.source-converters\scripts\blender-convert.py',
        'docs\source-converters.md',
        'docs\application-updates.md',
        "docs\releases\v$version.md", "docs\releases\v$version.en.md")
    foreach ($relative in $required) {
        if (-not (Test-Path -LiteralPath (Join-Path $appStage $relative) -PathType Leaf)) { throw "Missing packaged file: $relative" }
    }
    $unexpected = @(Get-ChildItem -LiteralPath $appStage -Recurse -File | Where-Object {
        $_.Extension -in @('.db', '.log', '.pyc', '.pdb', '.pfx') -or $_.Name -eq 'portable.flag'
    })
    if ($unexpected.Count -gt 0) { throw 'Private/generated files unexpectedly present in the package.' }
    if (Test-Path -LiteralPath (Join-Path $appStage '_cyinstall')) { throw 'Payload must not contain fabricated engine state.' }
    if (Test-Path -LiteralPath (Join-Path $appStage 'Updater')) { throw 'Legacy updater must not be present in a CyInstaller payload.' }
    & (Join-Path $PSScriptRoot 'check-windows-icon.ps1') -Executable (Join-Path $appStage 'CyEngineHub.Desktop.exe')

    & python (Join-Path $repoRoot 'scripts/check-release-privacy.py') --directory $appStage
    if ($LASTEXITCODE -ne 0) { throw 'Release privacy check failed before packaging.' }

    $releaseArguments = @('release', '--manifest', (Join-Path $repoRoot '.cyinstaller/cyinstaller.json'),
        '--changelog', $Changelog, '--app-dir', $appStage,
        '--version', $version, '--out', $assets)
    if ($PreviousUpdateManifest) { $releaseArguments += @('--previous', (Resolve-Path -LiteralPath $PreviousUpdateManifest).Path) }
    & $CyInstaller @releaseArguments
    if ($LASTEXITCODE -ne 0) { throw "CyInstaller release failed with exit code $LASTEXITCODE" }
    $archive = Join-Path $assets "CyEngineHub-$version-win-x64.zip"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    & python (Join-Path $repoRoot 'scripts/check-release-privacy.py') --zip $archive
    if ($LASTEXITCODE -ne 0) { throw 'Release archive privacy check failed.' }
    $manualCheckArguments = @('run', '--project', 'tools/qa/ManualPayloadSmoke/ManualPayloadSmoke.csproj', '-c', 'Release')
    # Repackaging reuses the validated binaries and existing verifier.
    if ($PackageOnly) { $manualCheckArguments += '--no-build' }
    Invoke-DotNet ($manualCheckArguments + @('--', $archive, $repoRoot))
    if ($EditorPluginRoot) {
        foreach ($editorVersion in @('4.27', '5.2', '5.3', '5.4', '5.5', '5.6', '5.7', '5.8')) {
            $editorArchive = Join-Path $EditorPluginRoot "CyEngineHub-Editor-UE_$editorVersion-alpha.zip"
            if (-not (Test-Path -LiteralPath $editorArchive -PathType Leaf)) { throw "Missing precompiled editor plugin: UE $editorVersion" }
            $editorZip = [IO.Compression.ZipFile]::OpenRead($editorArchive)
            try {
                foreach ($notice in @('LICENSE', 'NOTICE.md')) {
                    $entry = $editorZip.GetEntry("CyEngineHub/$notice")
                    if (-not $entry) { throw "Editor plugin archive lacks $notice; rebuild the archive before publishing." }
                    $reader = [IO.StreamReader]::new($entry.Open())
                    try { $actualNotice = $reader.ReadToEnd() } finally { $reader.Dispose() }
                    $expectedNotice = Get-Content -LiteralPath (Join-Path $repoRoot "extensions/unreal/CyEngineHub/$notice") -Raw
                    if ($actualNotice.Replace("`r", '').TrimEnd() -cne $expectedNotice.Replace("`r", '').TrimEnd()) {
                        throw "Editor plugin archive has outdated $notice; rebuild it before publishing."
                    }
                }
            } finally { $editorZip.Dispose() }
            & python (Join-Path $repoRoot 'scripts/check-release-privacy.py') --zip $editorArchive
            if ($LASTEXITCODE -ne 0) { throw 'Editor plugin archive privacy check failed.' }
            Copy-Item -LiteralPath $editorArchive -Destination $assets
        }
    }
    foreach ($portableName in @("CyEngineHub-$version-win-x64-portable.zip", "CyEngineHub-$version-win-x64-portable-payload.zip")) {
        $portableArchive = Join-Path $assets $portableName
        if (!(Test-Path -LiteralPath $portableArchive)) { throw "Missing complete portable distribution: $portableName" }
        & python (Join-Path $repoRoot 'scripts/check-release-privacy.py') --zip $portableArchive
        if ($LASTEXITCODE -ne 0) { throw 'Portable archive privacy check failed.' }
    }
    $documentationArchive = Join-Path $assets "CyEngineHub-Documentation-$version.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory((Join-Path $appStage 'Documentation'), $documentationArchive)
    & python (Join-Path $repoRoot 'scripts/check-release-privacy.py') --zip $documentationArchive
    if ($LASTEXITCODE -ne 0) { throw 'Offline documentation archive privacy check failed.' }
    $hashes = @(Get-ChildItem -LiteralPath $assets -File | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object Name | ForEach-Object {
        "$((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)"
    })
    [IO.File]::WriteAllLines((Join-Path $assets 'SHA256SUMS.txt'), $hashes, [Text.UTF8Encoding]::new($false))
    Write-Host "Release $version ready: $assets"
    Get-ChildItem -LiteralPath $assets | Select-Object Name, Length
} finally { Pop-Location }
