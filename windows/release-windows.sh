#!/bin/zsh
# Prepares a Windows release of AZ Itqan (mirrors ../AZ-Salah/release.sh):
#   ./release-windows.sh 1.6.0 "إيه الجديد في النسخة دي"
# Produces dist/AZ-Itqan-<ver>-Windows.zip and dist/version-windows.json — upload BOTH to the GitHub release
# tagged v<ver> — the SAME release as the Mac files (the app reads .../releases/latest/download/version-windows.json).
set -e
cd "$(dirname "$0")"
VERSION="$1"; NOTES="${2:-AZ Itqan for Windows}"
[[ -z "$VERSION" ]] && { echo 'Usage: ./release-windows.sh 1.6.0 "notes"'; exit 1; }
GITHUB_REPO="abdostudio/az-itqan"
for c in ../release.conf ../AZ-Salah/release.conf; do [[ -f $c ]] && source $c && break; done
DOTNET="${DOTNET:-$HOME/.local/dotnet/dotnet}"
NAME="AZ-Itqan-$VERSION-Windows"
OUT="dist/build"; STAGE="dist/stage/$NAME"

rm -rf "$OUT" "dist/stage" "dist/$NAME.zip" dist/version-windows.json
"$DOTNET" build src/AZItqan.csproj -c Release -p:Version="$VERSION" -p:AssemblyVersion="$VERSION.0" -p:FileVersion="$VERSION.0" -o "$OUT" -nologo -v q

mkdir -p "$STAGE/AZ Itqan"
cp -R "$OUT"/. "$STAGE/AZ Itqan/"
find "$STAGE" \( -name '*.pdb' -o -name '*.xml' -o -name '*.deps.json' \) -delete

# ---- installer scripts (plain ASCII so they work in any console code page) ----
cat > "$STAGE/Install.cmd" <<'CMD'
@echo off
setlocal
title AZ Itqan - Install
set "SRC=%~dp0AZ Itqan"
set "DST=%LOCALAPPDATA%\Programs\AZ Itqan"
if not exist "%SRC%\AZ Itqan.exe" (
  echo Please extract the whole zip first, then run Install.cmd from the extracted folder.
  pause & exit /b 1
)
echo Closing AZ Itqan if it is running...
taskkill /F /IM "AZ Itqan.exe" >nul 2>nul
timeout /t 1 /nobreak >nul
echo Installing to %DST% ...
if not exist "%DST%" mkdir "%DST%"
xcopy /E /Y /I /Q "%SRC%\*" "%DST%\" >nul
if errorlevel 1 ( echo Copy failed. & pause & exit /b 1 )
echo Creating Start menu shortcut...
powershell -NoProfile -ExecutionPolicy Bypass -Command "$s=(New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Programs')+'\AZ Itqan.lnk'); $s.TargetPath='%DST%\AZ Itqan.exe'; $s.WorkingDirectory='%DST%'; $s.Save()"
choice /C YN /M "Start AZ Itqan automatically when Windows starts"
if errorlevel 2 (
  reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "AZ Itqan" /f >nul 2>nul
) else (
  reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "AZ Itqan" /t REG_SZ /d "\"%DST%\AZ Itqan.exe\" --autostart" /f >nul
)
echo Done. Starting AZ Itqan...
start "" "%DST%\AZ Itqan.exe"
endlocal
CMD
cat > "$STAGE/Uninstall.cmd" <<'CMD'
@echo off
setlocal
title AZ Itqan - Uninstall
set "DST=%LOCALAPPDATA%\Programs\AZ Itqan"
taskkill /F /IM "AZ Itqan.exe" >nul 2>nul
timeout /t 1 /nobreak >nul
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "AZ Itqan" /f >nul 2>nul
powershell -NoProfile -ExecutionPolicy Bypass -Command "Remove-Item ([Environment]::GetFolderPath('Programs')+'\AZ Itqan.lnk') -ErrorAction SilentlyContinue"
if exist "%DST%" rmdir /S /Q "%DST%"
choice /C YN /M "Also delete your saved data (settings, journal, prayer log)"
if errorlevel 2 goto done
if exist "%APPDATA%\AZ Itqan" rmdir /S /Q "%APPDATA%\AZ Itqan"
:done
echo AZ Itqan was removed.
pause
endlocal
CMD
# Windows-style line endings for the .cmd files
for f in "$STAGE"/*.cmd; do sed -i '' 's/$/\r/' "$f"; done

mkdir -p dist
( cd dist/stage && zip -qr "../$NAME.zip" "$NAME" )

python3 - "$VERSION" "$NOTES" "https://github.com/$GITHUB_REPO/releases/download/v$VERSION/$NAME.zip" > dist/version-windows.json <<'PY'
import json, sys
print(json.dumps({"version": sys.argv[1], "notes": sys.argv[2], "url": sys.argv[3]}, ensure_ascii=False))
PY
rm -rf dist/stage dist/build

echo
echo "OK: dist/$NAME.zip  +  dist/version-windows.json"
echo "1) https://github.com/$GITHUB_REPO/releases/new"
echo "2) Tag: v$VERSION   Title: AZ Itqan $VERSION for Windows"
echo "3) Add dist/$NAME.zip and dist/version-windows.json next to the Mac files → Update release."
