# Use the user's existing GitHub/Git credentials only in this publishing process.
function Invoke-CyHubGitHub([string[]]$Arguments) {
    $repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
    $ghCommand = Get-Command gh -ErrorAction SilentlyContinue
    $gh = if ($env:CYHUB_GH_EXE) { $env:CYHUB_GH_EXE } elseif ($ghCommand) { $ghCommand.Source }
        else { Join-Path $repoRoot 'artifacts/privacy-tools-alpha3/gh/bin/gh.exe' }
    if (!(Test-Path -LiteralPath $gh)) { throw 'GitHub CLI is required for local publication.' }
    $previousToken = $env:GH_TOKEN
    $previousPrompt = $env:GIT_TERMINAL_PROMPT
    $previousInteractive = $env:GCM_INTERACTIVE
    $credentials = @{}
    try {
        if (!$env:GH_TOKEN -and !$env:GITHUB_TOKEN) {
            $env:GIT_TERMINAL_PROMPT = '0'; $env:GCM_INTERACTIVE = 'Never'
            $lines = "protocol=https`nhost=github.com`n`n" | git credential fill
            if ($LASTEXITCODE) { throw 'No GitHub credentials available in Git Credential Manager.' }
            foreach ($line in $lines) {
                $pair = $line.Split('=', 2)
                if ($pair.Count -eq 2) { $credentials[$pair[0]] = $pair[1] }
            }
            if (!$credentials['password']) { throw 'Git returned no GitHub credential.' }
            $env:GH_TOKEN = $credentials['password']
        }
        & $gh @Arguments
        $global:LASTEXITCODE = $LASTEXITCODE
    } finally {
        $env:GH_TOKEN = $previousToken
        $env:GIT_TERMINAL_PROMPT = $previousPrompt
        $env:GCM_INTERACTIVE = $previousInteractive
        $credentials.Clear(); $lines = $null
    }
}
