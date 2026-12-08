<#
.SYNOPSIS
  Packages a release of the Star Wars Squadrons DLSS Mod and, with -Publish, pushes it and creates the GitHub release.
.DESCRIPTION
  1. Checks the working tree is clean and reads the version from version.json (the tag is v<version>).
  2. Builds the add-on (Publishing-Release) and publishes the configurator (single self-contained exe).
  3. Stages dist\StarWarsSquadronsDLSSMod_v<version>\ :
       SWSquadronsDLSS.exe, README.md, CREDITS.md, CHANGELOG.md, Licenses\
       ModFiles\ (copied into the game folder by the configurator):
         dxgi.dll (ReShade with add-on support), Luma-Star Wars Squadrons.addon, nvngx_dlss.dll,
         Luma\ (shaders: Global, Includes, Star Wars Squadrons - no dumps, no .cso - and d3dcompiler_47.dll)
  4. Zips it to dist\StarWarsSquadronsDLSSMod_v<version>.zip and writes its .sha256 ("<hash>  <file>").
  5. -Publish: pushes the Luma submodule branch, the repository and the tag, then runs "gh release create" with the
     zip, the .sha256 and the CHANGELOG section of this version as notes.
#>
param(
    [switch]$Publish,
    [switch]$SkipBuild
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$luma = Join-Path $root 'Luma-Framework'
$game = 'Star Wars Squadrons'

function Invoke-Checked([scriptblock]$Command, [string]$What) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "$What failed ($LASTEXITCODE)." }
}

# ---- 1. Version and tree state ----
$version = (Get-Content (Join-Path $root 'version.json') -Raw | ConvertFrom-Json).version
if (-not $version) { throw 'No version in version.json.' }
$tag = "v$version"
$dirty = git -C $root status --porcelain
if ($dirty) { throw "The working tree isn't clean:`n$dirty" }
$lumaDirty = git -C $luma status --porcelain
if ($lumaDirty) { throw "The Luma submodule isn't clean:`n$lumaDirty" }
Write-Host "Release $tag" -ForegroundColor Cyan

# ---- 2. Builds ----
$addon = Join-Path $luma "Binaries\x64-Publishing-Release\Luma-$game.addon"
$publishDir = Join-Path $root 'Configurator\SWSquadronsDLSS\bin\Release\net8.0-windows\win-x64\publish'
if (-not $SkipBuild) {
    & (Join-Path $root 'build.ps1') -Configuration Publishing-Release
    Invoke-Checked { dotnet publish (Join-Path $root 'Configurator\SWSquadronsDLSS\SWSquadronsDLSS.csproj') -c Release -nologo -v q } 'Configurator publish'
}
foreach ($required in @($addon, (Join-Path $publishDir 'SWSquadronsDLSS.exe'))) {
    if (-not (Test-Path $required)) { throw "Build output not found: $required" }
}

# ---- 3. Staging ----
$name = "StarWarsSquadronsDLSSMod_$tag"
$dist = Join-Path $root 'dist'
$stage = Join-Path $dist $name
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$modFiles = Join-Path $stage 'ModFiles'
New-Item -ItemType Directory -Force $modFiles, (Join-Path $stage 'Licenses') | Out-Null

Copy-Item (Join-Path $publishDir 'SWSquadronsDLSS.exe') $stage
Copy-Item (Join-Path $root 'README.md'), (Join-Path $root 'CREDITS.md'), (Join-Path $root 'CHANGELOG.md') $stage
Copy-Item (Join-Path $luma 'LICENSE.md') (Join-Path $stage 'Licenses\Luma-Framework_LICENSE.md')
@'
Third-party components shipped in ModFiles:

- ReShade (dxgi.dll) - crosire - BSD 3-Clause License - https://github.com/crosire/reshade/blob/main/LICENSE.md
- NVIDIA DLSS (nvngx_dlss.dll) - NVIDIA Corporation - NVIDIA RTX SDKs License - https://github.com/NVIDIA/DLSS/blob/main/LICENSE.txt
- D3DCompiler (Luma\d3dcompiler_47.dll) - Microsoft Corporation - redistributable part of the Windows SDK
- Luma Framework (Luma-Star Wars Squadrons.addon, Luma\ shaders) - Filippo Tarpini and contributors - see Luma-Framework_LICENSE.md
'@ | Set-Content (Join-Path $stage 'Licenses\THIRD-PARTY.txt') -Encoding utf8

Copy-Item $addon (Join-Path $modFiles "Luma-$game.addon")
$reshade = Get-ChildItem (Join-Path $root 'Redist') -Recurse -Filter 'ReShade64.dll' -ErrorAction SilentlyContinue |
    Sort-Object FullName -Descending | Select-Object -First 1
if (-not $reshade) { throw 'ReShade (Redist\reshade-*\ReShade64.dll) not found.' }
Copy-Item $reshade.FullName (Join-Path $modFiles 'dxgi.dll')
Copy-Item (Join-Path $luma 'Source\External\NGX\bin\rel\nvngx_dlss.dll') $modFiles

# Luma's shader mount, filtered like Luma's own Scripts\package.ps1 (no dumps, no compiled .cso, no samples)
function Copy-Shaders([string]$Source, [string]$Destination, [bool]$IsGlobalRoot) {
    foreach ($entry in Get-ChildItem -LiteralPath $Source) {
        $target = Join-Path $Destination $entry.Name
        if ($entry.PSIsContainer) {
            if ($entry.Name -like 'Dump*' -or $entry.Name -in @('Unused', 'Dev', 'Sample')) { continue }
            if ($IsGlobalRoot -and $entry.Name -eq 'Textures') { continue } # only for UseLumaFastNoise projects
            Copy-Shaders $entry.FullName $target $false
            continue
        }
        if ($entry.Extension -notin @('.hlsl', '.hlsli', '.h')) { continue }
        New-Item -ItemType Directory -Force $Destination | Out-Null
        Copy-Item -LiteralPath $entry.FullName $target
    }
}
$shaderMount = Join-Path $modFiles 'Luma'
foreach ($mount in @('Global', 'Includes', $game)) {
    Copy-Shaders (Join-Path $luma "Shaders\$mount") (Join-Path $shaderMount $mount) ($mount -eq 'Global')
}
Copy-Item (Join-Path $luma 'Shaders\Decompiler\d3dcompiler_47.dll') $shaderMount

# ---- 4. Zip + checksum ----
$zip = Join-Path $dist "$name.zip"
$sha = "$zip.sha256"
Remove-Item $zip, $sha -ErrorAction SilentlyContinue
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
# Entries are written one by one: Windows PowerShell's ZipFile.CreateFromDirectory stores "\" separators, which the
# configurator's updater and most unzip tools don't treat as folders
$archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem $stage -Recurse -File) {
        $entryName = "$name/" + $file.FullName.Substring($stage.Length + 1).Replace('\', '/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entryName, [IO.Compression.CompressionLevel]::Optimal)
    }
} finally {
    $archive.Dispose()
}
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($sha, "$hash  $name.zip`n")
$size = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "Packaged: $zip ($size MB)" -ForegroundColor Green
Write-Host "SHA-256:  $hash"

if (-not $Publish) { return }

# ---- 5. Publish ----
if (-not (git -C $root tag -l $tag)) { throw "Tag $tag doesn't exist: create it first (git tag -a $tag)." }
$lumaBranch = git -C $luma branch --show-current
Invoke-Checked { git -C $luma push origin $lumaBranch } 'Luma submodule push'
$branch = git -C $root branch --show-current
Invoke-Checked { git -C $root push -u origin $branch } 'Repository push'
Invoke-Checked { git -C $root push origin $tag } 'Tag push'

# Notes: this version's CHANGELOG section
$changelog = Get-Content (Join-Path $root 'CHANGELOG.md') -Raw
$match = [regex]::Match($changelog, "(?ms)^## \[$([regex]::Escape($version))\][^\n]*\n(.*?)(?=^## \[|\z)")
$notes = if ($match.Success) { $match.Groups[1].Value.Trim() } else { "Release $tag" }
$notes += "`n`n**Install:** unzip, run ``SWSquadronsDLSS.exe`` and press **Install** (game closed). Requires an NVIDIA RTX GPU and the game in DX11 mode with Easy Anti-Cheat disabled (no online multiplayer)."
$notesFile = Join-Path $dist "$name.notes.md"
[IO.File]::WriteAllText($notesFile, $notes)
Invoke-Checked { gh release create $tag $zip $sha --repo HarlockBcn/swsquadrons_dlss_mod --title "Star Wars Squadrons DLSS Mod $tag" --notes-file $notesFile } 'GitHub release'
Write-Host "Released $tag" -ForegroundColor Green
