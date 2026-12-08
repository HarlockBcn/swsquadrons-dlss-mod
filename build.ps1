<#
.SYNOPSIS
  Builds the Star Wars Squadrons DLSS Mod add-on (Luma Framework module).
.PARAMETER Configuration
  Development-Release (shader dumping + dev tools), Test-Release or Publishing-Release (what ships to users).
.PARAMETER Deploy
  Copy the built add-on (and, outside Development, the Luma shader folder) into the game folder.
#>
param(
    [ValidateSet('Development-Release', 'Development-Debug', 'Test-Release', 'Publishing-Release')]
    [string]$Configuration = 'Development-Release',
    [switch]$Deploy,
    [string]$GamePath = 'D:\EA Games\STAR WARS Squadrons'
)
$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$luma = Join-Path $root 'Luma-Framework'
$project = Join-Path $luma 'Source\Games\Star Wars Squadrons\Star Wars Squadrons.vcxproj'

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vsPath = & $vswhere -latest -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vsPath) { throw 'Visual Studio with the C++ workload was not found.' }
$msbuild = Join-Path $vsPath 'MSBuild\Current\Bin\amd64\MSBuild.exe'

# Luma targets the v145 toolset (VS 2026). With VS 2022 we use v143 and the newest MSVC that has ATL.
$msvcRoot = Join-Path $vsPath 'VC\Tools\MSVC'
$msvc = Get-ChildItem $msvcRoot | Where-Object { Test-Path (Join-Path $_.FullName 'atlmfc\include\atlbase.h') } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (-not $msvc) { throw 'No MSVC toolset with ATL found. Install "C++ ATL for latest build tools".' }
$vsLine = & $vswhere -latest -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property catalog_productLineVersion
$toolset = if ([int]$vsLine -ge 2026) { 'v145' } else { 'v143' }

$sdk = '10.0.26100.0'
if (-not (Test-Path "${env:ProgramFiles(x86)}\Windows Kits\10\Include\$sdk")) { throw "Windows SDK $sdk is required." }

& $msbuild $project /nologo /m /nr:false /v:m `
    /p:Configuration=$Configuration /p:Platform=x64 `
    /p:PlatformToolset=$toolset /p:VCToolsVersion=$($msvc.Name) /p:WindowsTargetPlatformVersion=$sdk `
    /p:SolutionDir="$luma\\" /p:SolutionName=Luma
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)." }

$addon = Join-Path $luma "Binaries\x64-$Configuration\Luma-Star Wars Squadrons.addon"
if (-not (Test-Path $addon)) { throw "Build output not found: $addon" }
Write-Host "Built: $addon" -ForegroundColor Green

if ($Deploy) {
    if (Get-Process starwarssquadrons* -ErrorAction SilentlyContinue) { throw 'The game is running; close it before deploying.' }
    Copy-Item $addon $GamePath -Force
    # Runtime dependencies: ReShade (add-on build) as the dxgi.dll proxy, and the DLSS runtime shipped with Luma
    $reshade = Get-ChildItem (Join-Path $root 'Redist') -Recurse -Filter 'ReShade64.dll' -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
    if ($reshade) { Copy-Item $reshade.FullName (Join-Path $GamePath 'dxgi.dll') -Force }
    elseif (-not (Test-Path (Join-Path $GamePath 'dxgi.dll'))) { Write-Warning 'ReShade (Redist\reshade-*\ReShade64.dll) not found and no dxgi.dll in the game folder.' }
    Copy-Item (Join-Path $luma 'Source\External\NGX\bin\rel\nvngx_dlss.dll') $GamePath -Force
    $gameShaders = Join-Path $GamePath 'Luma'
    if ($Configuration -like 'Development-*' -and (Test-Path $gameShaders)) {
        # Development builds only fall back on the repo's Shaders folder when the game has no "Luma" folder: one left by a
        # release install or a Test/Publishing deploy makes them load its shaders instead (asserts, stale shaders)
        $aside = Join-Path $GamePath ('Luma.disabled-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
        Move-Item $gameShaders $aside
        Write-Warning "Moved the game's Luma shader folder to $aside (development builds use the repo's Shaders folder)."
    }
    if ($Configuration -notlike 'Development-*') {
        # Test/Publishing builds load shaders from "<game>\Luma\<GameName>"
        $shaderDst = Join-Path $GamePath 'Luma\Star Wars Squadrons'
        New-Item -ItemType Directory -Force $shaderDst | Out-Null
        Copy-Item (Join-Path $luma 'Shaders\Star Wars Squadrons\*') $shaderDst -Recurse -Force
    }
    Write-Host "Deployed to $GamePath" -ForegroundColor Green
}
