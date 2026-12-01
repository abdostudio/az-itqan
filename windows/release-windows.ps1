# Windows twin of release-windows.sh (which only runs on the Mac). Keep this file ASCII.
#   powershell -ExecutionPolicy Bypass -File release-windows.ps1 -Version 1.6.1 -NotesFile notes.txt
# Produces dist\AZ-Itqan-<ver>-Windows-Setup.exe (for people), dist\AZ-Itqan-<ver>-Windows-Download.zip (used by
# the in-app updater) and dist\version-windows.json. Needs Inno Setup 6 (winget install JRSoftware.InnoSetup).
# Add all THREE to the latest GitHub release.
# Use "Edit" on that release, next to the Mac files. Do not make a Windows-only release.
param([Parameter(Mandatory = $true)][string]$Version, [Parameter(Mandatory = $true)][string]$NotesFile)
$ErrorActionPreference = 'Stop'
$notes = (Get-Content -LiteralPath $NotesFile -Raw -Encoding UTF8).Trim()
Set-Location $PSScriptRoot

$name = "AZ-Itqan-$Version-Windows-Download"
$dist = Join-Path $PSScriptRoot 'dist'
$out = Join-Path $dist 'build'
$stage = Join-Path $dist "stage\$name"
$zip = Join-Path $dist "$name.zip"
foreach ($old in $out, (Join-Path $dist 'stage'), $zip) { if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Recurse -Force } }

dotnet build src\AZItqan.csproj -c Release "-p:Version=$Version" "-p:AssemblyVersion=$Version.0" "-p:FileVersion=$Version.0" -o $out -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'build failed' }

New-Item -ItemType Directory -Force (Join-Path $stage 'AZ Itqan') | Out-Null
Copy-Item (Join-Path $out '*') (Join-Path $stage 'AZ Itqan') -Recurse
Get-ChildItem $stage -Recurse -File | Where-Object { $_.Name -like '*.pdb' -or $_.Name -like '*.xml' -or $_.Name -like '*.deps.json' } | Remove-Item -Force

# Install.cmd / Uninstall.cmd: taken from the .sh so there is one source for both
$sh = (Get-Content release-windows.sh -Raw).Replace("`r`n", "`n")
foreach ($cmd in 'Install.cmd', 'Uninstall.cmd') {
    $m = [regex]::Match($sh, "(?s)cat > `"\`$STAGE/$cmd`" <<'CMD'`n(.*?)`nCMD`n")
    if (-not $m.Success) { throw "cannot find $cmd in release-windows.sh" }
    [IO.File]::WriteAllText((Join-Path $stage $cmd), $m.Groups[1].Value.Replace("`n", "`r`n") + "`r`n", [Text.Encoding]::ASCII)
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory((Join-Path $dist 'stage'), $zip)

$url = "https://github.com/abdostudio/az-itqan/releases/download/v$Version/$name.zip"
$json = [ordered]@{ version = $Version; notes = $notes; url = $url } | ConvertTo-Json -Compress
[IO.File]::WriteAllText((Join-Path $dist 'version-windows.json'), $json, (New-Object Text.UTF8Encoding($false)))

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found' }
& $iscc /Q "/DVersion=$Version" "/DSource=$(Join-Path $stage 'AZ Itqan')" installer.iss
if ($LASTEXITCODE -ne 0) { throw 'installer build failed' }
"OK: $(Join-Path $dist "AZ-Itqan-$Version-Windows-Setup.exe")"

Remove-Item -LiteralPath $out, (Join-Path $dist 'stage') -Recurse -Force
"OK: $zip"
"OK: $(Join-Path $dist 'version-windows.json')"
