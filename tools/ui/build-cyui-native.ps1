[CmdletBinding()]
param([string]$OutputRoot, [string]$SourcesRoot, [string]$CMake, [string]$CyMcpSource = $env:CYHUB_CYMCP_SOURCE,
    [string]$CurlRoot = $env:CURL_ROOT, [bool]$CodeMode = $true, [switch]$Insight,
    [string]$QuickJsSource = $env:CYMCP_QUICKJS_SOURCE_DIR,
    [string]$CyInsightSource = $env:FETCHCONTENT_SOURCE_DIR_CYINSIGHTLIB, [switch]$ConfigureOnly)
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$nativeRoot = Join-Path $repoRoot 'native/CyEngineHub.CyUI'
$lock = Get-Content -LiteralPath (Join-Path $nativeRoot 'dependencies.lock.json') -Raw | ConvertFrom-Json
if (!$SourcesRoot) { $SourcesRoot = Join-Path $repoRoot 'artifacts/cyui-migration-dependencies' }
if (!$OutputRoot) { $OutputRoot = Join-Path $repoRoot 'artifacts/cyui-native' }
if (!$CMake) {
    $command = Get-Command cmake -ErrorAction SilentlyContinue
    if ($command) { $CMake = $command.Source }
    elseif ($env:OS -eq 'Windows_NT') {
        $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
        $installation = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
        $CMake = Join-Path $installation 'Common7/IDE/CommonExtensions/Microsoft/CMake/CMake/bin/cmake.exe'
    }
}
if (!$CMake -or !(Test-Path -LiteralPath $CMake)) { throw 'CMake 3.24+ and a C++20 toolchain are required.' }
New-Item -ItemType Directory -Path $SourcesRoot -Force | Out-Null
function Get-PinnedSource($name, $dependency, $localSource = '') {
    $path = Join-Path $SourcesRoot ($name + '-' + $dependency.revision)
    if (!(Test-Path -LiteralPath $path)) {
        if ($localSource) {
            & git clone --local --no-hardlinks --no-checkout $localSource $path
            if ($LASTEXITCODE -ne 0) { throw "Local clone failed: $name" }
        } else {
            & git clone --filter=blob:none --no-checkout $dependency.repository $path
            if ($LASTEXITCODE -ne 0) { throw "Clone failed: $name" }
            & git -C $path fetch --depth 1 origin $dependency.revision
            if ($LASTEXITCODE -ne 0) { throw "Fetch failed: $name" }
        }
        & git -C $path checkout --detach $dependency.revision
        if ($LASTEXITCODE -ne 0) { throw "Checkout failed: $name" }
    }
    $actual = & git -C $path rev-parse HEAD
    if ($LASTEXITCODE -ne 0 -or $actual -ne $dependency.revision) { throw "Unexpected revision in $path" }
    if (@(& git -C $path status --porcelain --untracked-files=no).Count -ne 0) { throw "Dependency has local modifications: $path" }
    return $path
}
$workspaceRoot = Split-Path -Parent $repoRoot
$cyuiLocal = Join-Path $workspaceRoot 'CyImgui_Interface'
# A shared checkout may have uncommitted work: clone only its committed objects.
$cyuiCommittedSource = ''
if (Test-Path -LiteralPath $cyuiLocal -PathType Container) {
    $localCommit = "$($lock.cyui.revision)^{commit}" | & git -C $cyuiLocal cat-file '--batch-check=%(objectname)'
    if ($LASTEXITCODE -eq 0 -and $localCommit -eq $lock.cyui.revision) { $cyuiCommittedSource = $cyuiLocal }
}
$cyui = if (($env:OS -eq 'Windows_NT') -and (Test-Path -LiteralPath $cyuiLocal) -and
    (& git -C $cyuiLocal rev-parse HEAD) -eq $lock.cyui.revision -and
    @(& git -C $cyuiLocal status --porcelain --untracked-files=no).Count -eq 0) { $cyuiLocal }
else { Get-PinnedSource 'CyUI' $lock.cyui $cyuiCommittedSource }
$cyuiRevision = & git -C $cyui rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $cyuiRevision -ne $lock.cyui.revision) { throw 'CyUI revision does not match the dependency lock.' }
$cimgui = Get-PinnedSource 'cimgui' $lock.cimgui
$sdkLocal = Join-Path $workspaceRoot 'CyMCPSDK'
if (!$CyMcpSource -and (Test-Path -LiteralPath $sdkLocal -PathType Container)) {
    $CyMcpSource = $sdkLocal
}
$sdkDependencyRoot = $CyMcpSource
$CyMcpSource = Get-PinnedSource 'CyMCPSDK' $lock.cymcp $CyMcpSource
$sdkRevision = & git -C $CyMcpSource rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $sdkRevision -ne $lock.cymcp.revision -or
    @(& git -C $CyMcpSource status --porcelain --untracked-files=no).Count -ne 0) {
    throw "CyMCPSDK must match the clean pinned revision $($lock.cymcp.revision): $CyMcpSource"
}
& git -C $cimgui submodule update --init --depth 1 imgui
if ($LASTEXITCODE -ne 0) { throw 'Pinned ImGui submodule could not be prepared.' }
$imguiRevision = & git -C (Join-Path $cimgui 'imgui') rev-parse HEAD
if ($imguiRevision -ne $lock.imgui.revision) { throw 'ImGui submodule does not match the C# ABI lock.' }
if (@(& git -C (Join-Path $cimgui 'imgui') status --porcelain --untracked-files=no).Count -ne 0) { throw 'Pinned ImGui sources have local modifications.' }
$options = @('-S', $nativeRoot, '-B', $OutputRoot, "-DCYHUB_CYUI_SOURCE=$cyui", "-DCYHUB_CYUI_REVISION=$cyuiRevision", "-DCYHUB_CIMGUI_SOURCE=$cimgui", "-DCYHUB_CYMCP_SOURCE=$CyMcpSource", "-DCYHUB_CYMCP_REVISION=$sdkRevision", '-DCMAKE_BUILD_TYPE=Release')
$options += @("-DCYMCP_BUILD_CODE_MODE=$($CodeMode.ToString().ToUpperInvariant())", "-DCYMCP_ENABLE_INSIGHT=$($Insight.IsPresent.ToString().ToUpperInvariant())")
if ($QuickJsSource) { $options += "-DCYMCP_QUICKJS_SOURCE_DIR=$([IO.Path]::GetFullPath($QuickJsSource))" }
if ($CyInsightSource) { $options += "-DFETCHCONTENT_SOURCE_DIR_CYINSIGHTLIB=$([IO.Path]::GetFullPath($CyInsightSource))" }
if ($env:OS -eq 'Windows_NT') { $options += @('-G', 'Visual Studio 17 2022', '-A', 'x64', '-T', 'v143') }
# Keep the bridge's static MSVC runtime: build a matching libcurl from its pinned
# source archive rather than picking an arbitrary development binary from the SDK.
if (!$CurlRoot -and ($env:OS -eq 'Windows_NT')) {
    $curlName = "curl-$($lock.curl.version)"
    $CurlRoot = Join-Path $OutputRoot "$curlName-mt"
    if (!(Test-Path -LiteralPath (Join-Path $CurlRoot 'lib/cmake/CURL/CURLConfig.cmake'))) {
        $curlArchive = Join-Path $SourcesRoot "$curlName.zip"
        if (!(Test-Path -LiteralPath $curlArchive)) {
            $localArchive = if ($sdkDependencyRoot) { Join-Path $sdkDependencyRoot ".tools/curl/$curlName.zip" } else { '' }
            if ($localArchive -and (Test-Path -LiteralPath $localArchive)) { Copy-Item -LiteralPath $localArchive -Destination $curlArchive }
            else { Invoke-WebRequest -Uri $lock.curl.url -OutFile $curlArchive -UseBasicParsing }
        }
        if ((Get-FileHash -LiteralPath $curlArchive -Algorithm SHA256).Hash -ne $lock.curl.sha256) { throw 'Unexpected libcurl source archive checksum.' }
        $curlSource = Join-Path $SourcesRoot $curlName
        if (!(Test-Path -LiteralPath (Join-Path $curlSource 'CMakeLists.txt'))) { Expand-Archive -LiteralPath $curlArchive -DestinationPath $SourcesRoot }
        $curlBuild = Join-Path $OutputRoot "$curlName-build"
        & $CMake -S $curlSource -B $curlBuild -G 'Visual Studio 17 2022' -A x64 -T v143 "-DCMAKE_INSTALL_PREFIX=$CurlRoot" `
            -DBUILD_SHARED_LIBS=OFF -DBUILD_STATIC_LIBS=ON -DCURL_STATIC_CRT=ON -DBUILD_CURL_EXE=OFF `
            -DBUILD_TESTING=OFF -DBUILD_EXAMPLES=OFF -DBUILD_LIBCURL_DOCS=OFF -DBUILD_MISC_DOCS=OFF `
            -DCURL_USE_SCHANNEL=ON -DCURL_USE_OPENSSL=OFF -DCURL_ZLIB=OFF -DCURL_ZSTD=OFF -DCURL_BROTLI=OFF `
            -DCURL_USE_LIBPSL=OFF -DCURL_USE_LIBSSH2=OFF -DCURL_USE_LIBSSH=OFF
        if ($LASTEXITCODE -ne 0) { throw 'libcurl configuration failed.' }
        & $CMake --build $curlBuild --config Release --parallel 2
        if ($LASTEXITCODE -ne 0) { throw 'libcurl build failed.' }
        & $CMake --install $curlBuild --config Release
        if ($LASTEXITCODE -ne 0) { throw 'libcurl installation failed.' }
    }
}
if ($CurlRoot) { $options += @("-DCURL_ROOT=$CurlRoot", "-DCURL_DIR=$CurlRoot/lib/cmake/CURL") }
& $CMake @options
if ($LASTEXITCODE -ne 0) { throw 'CyUI native configuration failed.' }
if (!$ConfigureOnly) {
    & $CMake --build $OutputRoot --config Release --parallel 2
    if ($LASTEXITCODE -ne 0) { throw 'CyUI native build failed.' }
    & (Join-Path (Split-Path $CMake) 'ctest') --test-dir $OutputRoot -C Release --parallel 4 --output-on-failure
    if ($LASTEXITCODE -ne 0) { throw 'CyUI native contract tests failed.' }
}
