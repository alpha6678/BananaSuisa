#Requires -Version 5.1
<#
.SYNOPSIS
  Cria tag Git e publica GitHub Release (app Windows, Launcher, OS ou app da placa).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)] [string] $App,
    [Parameter(Mandatory = $true)] [string] $Version,
    [string] $TagPrefix
)

$ErrorActionPreference = 'Stop'
$ScriptRoot = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$ProjectRoot = Split-Path -Parent $ScriptRoot
. (Join-Path $ScriptRoot 'esp-idf-env.ps1')
. (Join-Path $ScriptRoot 'github-actor.ps1')
. (Join-Path $ScriptRoot 'console-ui.ps1')

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw "GitHub CLI (gh) nao encontrado no PATH. Instale em https://cli.github.com/."
}
if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    throw "git nao encontrado no PATH."
}

function Get-ReleaseKind {
    param([string] $Name)
    if ($Name -ieq 'Launcher') { return 'launcher' }
    if ($Name -in @('OS', 'RibanenseESP', 'Esp')) { return 'os' }
    $espManifest = Join-Path $ProjectRoot "firmware\apps\$Name\app.json"
    if (Test-Path -LiteralPath $espManifest) { return 'esp-app' }
    return 'win-app'
}

function Set-JsonField {
    param([string] $Path, [string] $Name, [string] $Value)
    $content = Get-Content -LiteralPath $Path -Raw
    $pattern = "(`"$Name`"\s*:\s*`")[^`"]*(`")"
    if (-not [regex]::IsMatch($content, $pattern)) {
        throw "Campo '$Name' nao encontrado em $Path"
    }
    $updated = [regex]::Replace($content, $pattern, { param($m) "$($m.Groups[1].Value)$Value$($m.Groups[2].Value)" }, 1)
    Set-Content -LiteralPath $Path -Value $updated -Encoding UTF8 -NoNewline
}

function Invoke-PointerCommit {
    param(
        [string[]] $Files = @(),
        [string[]] $TreePaths = @(),
        [string] $Message
    )
    Push-Location $ProjectRoot
    try {
        foreach ($f in $Files) {
            if (-not (Test-Path -LiteralPath $f)) { throw "Arquivo ausente para commit: $f" }
            & git add -- $f
            if ($LASTEXITCODE -ne 0) { throw "git add falhou: $f" }
        }
        foreach ($p in $TreePaths) {
            if (-not (Test-Path -LiteralPath $p)) { throw "Caminho ausente para commit: $p" }
            & git add -A -- $p
            if ($LASTEXITCODE -ne 0) { throw "git add -A falhou: $p" }
        }
        $staged = @(& git diff --cached --name-only | Where-Object { $_ })
        if ($staged.Count -eq 0) {
            Write-Host "Nada novo para commitar em ponteiro de release." -ForegroundColor Yellow
            return
        }
        Invoke-GitAsActor -GitArgs @('commit', '-m', $Message) -FailureMessage "git commit do ponteiro falhou."
        Invoke-GitAsActor -GitArgs @('push', 'origin', 'HEAD') -FailureMessage "git push do ponteiro falhou."
    }
    finally {
        Pop-Location
    }
}

function Get-PreviousPayloadVersion {
    param(
        [Parameter(Mandatory)] [string] $Prefix,
        [Parameter(Mandatory)] [string] $Current
    )
    $currentCore = ($Current -split '[-+]')[0]
    if ($currentCore -notmatch '^\d+\.\d+\.\d+$') { return $null }
    $currentVersion = [version] $currentCore
    $best = $null
    $bestVersion = $null
    foreach ($tag in @(& git tag --list "$Prefix*")) {
        if ([string]::IsNullOrWhiteSpace($tag)) { continue }
        if (-not $tag.StartsWith($Prefix)) { continue }
        $text = $tag.Substring($Prefix.Length)
        $core = ($text -split '[-+]')[0]
        if ($core -notmatch '^\d+\.\d+\.\d+$') { continue }
        $parsed = [version] $core
        if ($parsed -ge $currentVersion) { continue }
        if ($null -eq $bestVersion -or $parsed -gt $bestVersion) {
            $bestVersion = $parsed
            $best = $text
        }
    }
    return $best
}

function Expand-PreviousPayload {
    param(
        [Parameter(Mandatory)] [string] $Tag,
        [Parameter(Mandatory)] [string] $AssetName,
        [Parameter(Mandatory)] [string] $Destination
    )
    if (Test-Path -LiteralPath $Destination) {
        Remove-Item -LiteralPath $Destination -Recurse -Force
    }
    New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    $downloadDir = Join-Path $Destination '_download'
    New-Item -ItemType Directory -Path $downloadDir -Force | Out-Null
    try {
        Invoke-GhAsActor -GhArgs @(
            'release', 'download', $Tag,
            '--pattern', $AssetName,
            '--dir', $downloadDir,
            '--clobber'
        ) -FailureMessage "download da release anterior falhou."
    }
    catch {
        Write-Host "Sem pacote anterior ($AssetName em $Tag). Delta omitido." -ForegroundColor Yellow
        return $false
    }
    $zip = Get-ChildItem -LiteralPath $downloadDir -Filter '*.zip' -File | Select-Object -First 1
    if (-not $zip) {
        Write-Host "Release $Tag nao tem zip. Delta omitido." -ForegroundColor Yellow
        return $false
    }
    Expand-Archive -LiteralPath $zip.FullName -DestinationPath $Destination -Force
    Remove-Item -LiteralPath $downloadDir -Recurse -Force
    return $true
}

if ($Version -match '^\d+\.\d+$') {
    $Version = "$Version.0"
}

function Set-OsEmbeddedVersion {
    param([Parameter(Mandatory)] [string] $Ver)
    $header = Join-Path $ProjectRoot 'firmware\esp-sdk\components\board\include\ribanense_esp_version.h'
    if (-not (Test-Path -LiteralPath $header)) {
        throw "ribanense_esp_version.h nao encontrado: $header"
    }
    $content = Get-Content -LiteralPath $header -Raw
    $pattern = '(#define\s+RIBANENSEESP_VERSION\s+")[^"]+(")'
    if (-not [regex]::IsMatch($content, $pattern)) {
        throw "RIBANENSEESP_VERSION nao encontrado em $header"
    }
    $content = [regex]::Replace($content, $pattern, { param($m) "$($m.Groups[1].Value)$Ver$($m.Groups[2].Value)" }, 1)
    Set-Content -LiteralPath $header -Value $content -Encoding UTF8 -NoNewline
    $fw = Join-Path $ProjectRoot 'firmware\ribanense-esp\firmware.json'
    if (Test-Path -LiteralPath $fw) {
        Set-JsonField -Path $fw -Name 'version' -Value $Ver
    }
    return @($header, $fw)
}

$kind = Get-ReleaseKind -Name $App
if (-not $TagPrefix) {
    $TagPrefix = switch ($kind) {
        'launcher' { 'launcher-v' }
        'os' { 'ribanense-esp-v' }
        'esp-app' {
            $m = Get-Content -LiteralPath (Join-Path $ProjectRoot "firmware\apps\$App\app.json") -Raw | ConvertFrom-Json
            if ($m.githubTagPrefix) { [string] $m.githubTagPrefix } else { "esp-$($App.ToLowerInvariant())-v" }
        }
        default { "$($App.ToLowerInvariant())-v" }
    }
}
$tag = "$TagPrefix$Version"

Push-Location $ProjectRoot
try {
    $actor = Get-GithubActor
    Write-Host ""
    Write-Host ("Conta do release: {0} ({1} <{2}>)." -f $actor.Login, $actor.Name, $actor.Email) -ForegroundColor Cyan

    $existing = & git tag --list $tag
    if ($existing) {
        throw "Tag '$tag' ja existe. Remova (git tag -d $tag) ou use outra versao."
    }

    $outName = switch ($kind) {
        'launcher' { 'Launcher' }
        'os' { 'RibanenseESP' }
        'esp-app' { "Esp$App" }
        default { $App }
    }

    Start-RbStepBlock -Steps @("Pacote $App $Version", 'Tag e release')
    try {
        Update-RbStep -Index 0 -State 'running'
        $previousDir = $null
        $fromVersion = $null
        if ($kind -in @('launcher', 'win-app')) {
            $prefixForPrev = $TagPrefix
            $fromVersion = Get-PreviousPayloadVersion -Prefix $prefixForPrev -Current $Version
            if ($fromVersion) {
                $prevTag = "$prefixForPrev$fromVersion"
                $prevAsset = if ($kind -eq 'launcher') {
                    "launcher-$fromVersion-win-x64.zip"
                } else {
                    "$($App.ToLowerInvariant())-$fromVersion-win-x64.zip"
                }
                $previousDir = Join-Path $ProjectRoot "artifacts\publish\_previous\$outName"
                if (-not (Expand-PreviousPayload -Tag $prevTag -AssetName $prevAsset -Destination $previousDir)) {
                    $previousDir = $null
                    $fromVersion = $null
                }
            }
        }
        $publishLines = @(
            Invoke-RbExternal -Script {
                switch ($kind) {
                    'launcher' {
                        & "$ScriptRoot\publish-launcher.ps1" -Version $Version -PreviousDir $previousDir -FromVersion $fromVersion
                        & "$ScriptRoot\publish-launcher-setup.ps1" -Version $Version
                    }
                    'os' {
                        $osFiles = @(Set-OsEmbeddedVersion -Ver $Version)
                        Invoke-PointerCommit -Files $osFiles -Message "chore(release): RibanenseESP $Version"
                        & "$ScriptRoot\publish-os.ps1" -Version $Version
                    }
                    'esp-app' {
                        & "$ScriptRoot\publish-esp-app.ps1" -App $App -Version $Version
                    }
                    default {
                        & "$ScriptRoot\publish-module.ps1" -App $App -Version $Version -PreviousDir $previousDir -FromVersion $fromVersion
                    }
                }
            } -Label 'Compilando' -ProgressPattern '^\[(\d+)/(\d+)\]' -FailurePrefix "publish falhou para $App"
        )
        foreach ($line in ($publishLines | Where-Object { $_ -match 'binary size|SHA256|Zip' } | Select-Object -Last 3)) {
            Write-RbTick ('  ' + $line.Trim())
        }
        Update-RbStep -Index 0 -State 'ok'
        Update-RbStep -Index 1 -State 'running'
    }
    catch {
        Update-RbStep -Index 0 -State 'fail'
        Stop-RbStepBlock
        throw
    }

    $outDir = Join-Path $ProjectRoot "artifacts\publish\$outName"
    $gh = Get-GithubOwnerRepo -ProjectRoot $ProjectRoot

    $assetBaseName = switch ($kind) {
        'launcher' { "launcher-$Version-win-x64.exe" }
        'os' { "ribanense-esp-$Version.bin" }
        'esp-app' {
            $m = Get-Content -LiteralPath (Join-Path $ProjectRoot "firmware\apps\$App\app.json") -Raw | ConvertFrom-Json
            $slug = if ($m.id -match '([^.]+)$') { $Matches[1] } else { $App.ToLowerInvariant() }
            "esp-$slug-$Version.zip"
        }
        default { "$($App.ToLowerInvariant())-$Version-win-x64.zip" }
    }
    $assetPath = Join-Path $outDir $assetBaseName
    $shaPath = "$assetPath.sha256"
    $manifestPath = Join-Path $outDir 'app.json'

    if (-not (Test-Path -LiteralPath $assetPath)) { throw "Asset nao encontrado: $assetPath" }
    if (-not (Test-Path -LiteralPath $shaPath)) { throw "SHA256 nao encontrado: $shaPath" }

    Write-RbTick ("Criando tag {0} e enviando para origin..." -f $tag) 'Cyan'    & git tag $tag
    if ($LASTEXITCODE -ne 0) { throw "git tag falhou." }
    Invoke-GitAsActor -GitArgs @('push', 'origin', $tag) -FailureMessage "git push origin $tag falhou; release abortado."

    $releaseTitle = switch ($kind) {
        'launcher' { "Ribanense Soluções Launcher $Version" }
        'os' { "RibanenseESP $Version" }
        'esp-app' { "RibanenseESP $App $Version" }
        default { "$App $Version" }
    }
    $releaseNotes = switch ($kind) {
        'os' { "Release automatizado do OS RibanenseESP $Version." }
        'esp-app' { "Release automatizado do app da placa $App $Version." }
        'launcher' { "Release automatizado do Launcher $Version (exe unico para instalar e pasta com delta para quem ja instalou)." }
        default { "Release automatizado de $App $Version." }
    }

    Write-RbTick ("Publicando release {0}..." -f $tag) 'Cyan'
    $extraAssets = @()
    if ($kind -in @('launcher', 'win-app')) {
        $manifestPayload = Join-Path $outDir 'payload-manifest.json'
        if (Test-Path -LiteralPath $manifestPayload) { $extraAssets += $manifestPayload }
        $extraAssets += @(Get-ChildItem -LiteralPath $outDir -File -Filter 'delta-from-*' | ForEach-Object { $_.FullName })
    }
    if ($kind -eq 'launcher') {
        # O launcher 0.1.21/0.1.22, se achar um .zip na release, tenta renomear a
        # pasta com o processo aberto. O Windows recusa e a atualizacao nao reinicia.
        # Sem o zip, esse atualizador troca o .exe unico, que o Windows permite.
        # O zip continua sendo gerado no publish para o delta da versao seguinte.
        Write-Host "Launcher: zip omitido nesta release para o atualizador antigo conseguir trocar o exe." -ForegroundColor Yellow
        $setupAsset = Join-Path $outDir "RibanenseSolucoesSetup-$Version.exe"
        if (Test-Path -LiteralPath $setupAsset) {
            $extraAssets += $setupAsset
            $extraAssets += "$setupAsset.sha256"
        }
    }
    $ghArgs = @('release', 'create', $tag, $assetPath, $shaPath) + $extraAssets + @('--title', $releaseTitle, '--notes', $releaseNotes)
    if ($kind -in @('win-app', 'esp-app') -and (Test-Path -LiteralPath $manifestPath)) {
        $ghArgs += $manifestPath
    }
    Invoke-GhAsActor -GhArgs $ghArgs -FailureMessage "gh release create falhou."

    $hash = ((Get-Content -LiteralPath $shaPath -Raw).Trim() -split '\s+')[0]
    if ($kind -eq 'os') {
        $fw = Join-Path $ProjectRoot 'firmware\ribanense-esp\firmware.json'
        $distDir = Join-Path $ProjectRoot 'firmware\ribanense-esp\dist'
        New-Item -ItemType Directory -Force -Path $distDir | Out-Null
        Get-ChildItem -LiteralPath $distDir -Filter 'ribanense-esp-*.bin' -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -ne $assetBaseName } |
            Remove-Item -Force
        $distBin = Join-Path $distDir $assetBaseName
        Copy-Item -LiteralPath $assetPath -Destination $distBin -Force
        $url = "https://raw.githubusercontent.com/$($gh.Owner)/$($gh.Repo)/main/firmware/ribanense-esp/dist/$assetBaseName"
        Set-JsonField -Path $fw -Name 'version' -Value $Version
        Set-JsonField -Path $fw -Name 'url' -Value $url
        Set-JsonField -Path $fw -Name 'sha256' -Value $hash
        Invoke-PointerCommit -Files @($fw) -TreePaths @($distDir) -Message "chore(release): firmware.json $Version"
    }
    elseif ($kind -eq 'esp-app') {
        $cat = Join-Path $ProjectRoot 'catalog\esp-catalog.json'
        $m = Get-Content -LiteralPath (Join-Path $ProjectRoot "firmware\apps\$App\app.json") -Raw | ConvertFrom-Json
        $url = "https://github.com/$($gh.Owner)/$($gh.Repo)/releases/download/$tag/$assetBaseName"
        $raw = Get-Content -LiteralPath $cat -Raw
        $id = [regex]::Escape([string] $m.id)
        if ($raw -notmatch $id) {
            throw "App '$($m.id)' nao esta em catalog/esp-catalog.json."
        }
        $doc = $raw | ConvertFrom-Json
        $hit = $false
        foreach ($entry in $doc.apps) {
            if ($entry.id -eq $m.id) {
                $entry.version = $Version
                $entry.url = $url
                $entry.sha256 = $hash
                $hit = $true
            }
        }
        if (-not $hit) { throw "Entrada do catalogo nao encontrada para $($m.id)." }
        $doc | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $cat -Encoding UTF8
        Invoke-PointerCommit -Files @($cat) -Message "chore(release): esp-catalog $($m.id) $Version"
    }

    Update-RbStep -Index 1 -State 'ok'
    Stop-RbStepBlock
    Write-Output ("Release {0} publicado." -f $tag)
}
finally {
    if (Get-Command Stop-RbStepBlock -ErrorAction SilentlyContinue) { Stop-RbStepBlock }
    Pop-Location
}
