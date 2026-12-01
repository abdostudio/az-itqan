#!/bin/zsh
# ./make-dmg.sh <version>  →  dist/AZ-Itqan-<version>.dmg  (drag the app onto Applications).
set -e
cd "$(dirname "$0")"
VERSION="$1"; APP="dist/AZ Itqan.app"; VOL="AZ Itqan"
OUT="dist/AZ-Itqan-$VERSION-Mac-Download.dmg"
TMP=$(mktemp -d); STAGE="$TMP/stage"; mkdir -p "$STAGE/.background"
ditto "$APP" "$STAGE/AZ Itqan.app"
ln -s /Applications "$STAGE/Applications"
.build/release/AZSalah --dmg-bg "$TMP/bg.png" 1
.build/release/AZSalah --dmg-bg "$TMP/bg@2x.png" 2
tiffutil -cathidpicheck "$TMP/bg.png" "$TMP/bg@2x.png" -out "$STAGE/.background/bg.tiff" >/dev/null
hdiutil detach "/Volumes/$VOL" >/dev/null 2>&1 || true
hdiutil create -volname "$VOL" -srcfolder "$STAGE" -fs HFS+ -format UDRW -ov "$TMP/rw.dmg" >/dev/null
hdiutil attach "$TMP/rw.dmg" -noautoopen >/dev/null
# Window layout (needs permission to control Finder the first time).
osascript <<OSA || echo "!! Finder layout not applied"
tell application "Finder"
  tell disk "$VOL"
    open
    delay 1
    set current view of container window to icon view
    set toolbar visible of container window to false
    set statusbar visible of container window to false
    set the bounds of container window to {200, 120, 800, 548}
    set arrangement of icon view options of container window to not arranged
    set icon size of icon view options of container window to 112
    set background picture of icon view options of container window to file ".background:bg.tiff"
    set position of item "AZ Itqan.app" of container window to {440, 190}
    set position of item "Applications" of container window to {160, 190}
    update without registering applications
    delay 3
    close
    open
    delay 3
    close
  end tell
end tell
OSA
sync; sleep 5
hdiutil detach "/Volumes/$VOL" >/dev/null
rm -f "$OUT"
hdiutil convert "$TMP/rw.dmg" -format UDZO -o "$OUT" >/dev/null
rm -rf "$TMP"
echo "DMG: $OUT"
