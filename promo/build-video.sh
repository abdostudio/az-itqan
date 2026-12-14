#!/bin/bash
# Builds the video renderer: a throwaway copy of the app sources plus promo/swift. The app itself never contains this code.
# Output: .build/promo/release/AZSalah (run it from the repo root with --promo4 promo/v1.6 [--ad], --video, --notch-demo).
set -euo pipefail
cd "$(dirname "$0")/.."
SRC=.build/promo-src
rm -rf "$SRC"
mkdir -p "$SRC"
cp -R Package.swift Sources "$SRC/"
[ -f Package.resolved ] && cp Package.resolved "$SRC/"
cp promo/swift/*.swift "$SRC/Sources/AZSalah/"
patch -d "$SRC" -p1 --quiet < promo/swift/app.patch
swift build -c release --package-path "$SRC" --scratch-path .build/promo
