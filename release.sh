#!/bin/zsh
# Prepares a release of AZ Itqan for GitHub:
#   ./release.sh 1.2.0 "إيه الجديد في النسخة دي"
# Produces dist/AZ-Itqan-<version>.zip and dist/version.json — upload BOTH to a new GitHub release
# tagged v<version> (github.com/<repo>/releases/new). The app checks the latest release's version.json.
set -e
cd "$(dirname "$0")"
VERSION="$1"; NOTES="$2"
[[ -z "$VERSION" || -z "$NOTES" ]] && { echo 'Usage: ./release.sh 1.2.0 "notes"'; exit 1; }
source ./release.conf
[[ -z "$GITHUB_REPO" ]] && { echo "Set GITHUB_REPO in release.conf first (username/repo)."; exit 1; }

PLIST=Resources/Info.plist
BUILD=$(( $(/usr/libexec/PlistBuddy -c "Print :CFBundleVersion" $PLIST) + 1 ))
/usr/libexec/PlistBuddy -c "Set :CFBundleShortVersionString $VERSION" $PLIST
/usr/libexec/PlistBuddy -c "Set :CFBundleVersion $BUILD" $PLIST

./build.sh
ZIP="AZ-Itqan-$VERSION-update-only.zip"
rm -f "dist/$ZIP"
ditto -c -k --keepParent "dist/AZ Itqan.app" "dist/$ZIP"

# Sparkle appcast: signed with the EdDSA key in this Mac's Keychain (never in the repo).
TMP=$(mktemp -d); cp "dist/$ZIP" "$TMP/"
.build/artifacts/sparkle/Sparkle/bin/generate_appcast --account az-itqan \
  --download-url-prefix "https://github.com/$GITHUB_REPO/releases/download/v$VERSION/" -o dist/appcast.xml "$TMP"
rm -rf "$TMP"

# The DMG is what people download (drag to Applications); the zip is only for Sparkle updates.
./make-dmg.sh "$VERSION"
DMG="AZ-Itqan-$VERSION-Mac-Download.dmg"

python3 - "$VERSION" "$NOTES" "https://github.com/$GITHUB_REPO/releases/download/v$VERSION/$DMG" > dist/version.json <<'PY'
import json, sys
print(json.dumps({"version": sys.argv[1], "notes": sys.argv[2], "url": sys.argv[3]}, ensure_ascii=False))
PY

echo
echo "✓ جاهز: dist/$DMG  +  dist/$ZIP"
echo "١) افتح https://github.com/$GITHUB_REPO/releases/new"
echo "٢) Tag: v$VERSION   ·   Title: AZ Itqan $VERSION for Mac"
echo "٣) اسحب الـ ٤ ملفات dist/$DMG و dist/$ZIP و dist/version.json و dist/appcast.xml في خانة الملفات، واكتب إيه الجديد، واضغط Publish release"
