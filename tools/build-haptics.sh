#!/bin/zsh
# Build the trackpad-haptics bundle (plan 24) into the Unity project's Plugins/macOS.
# The Editor cannot unload a loaded bundle: restart it after rebuilding.
set -e
root="$(cd "$(dirname "$0")/.." && pwd)"
src="$root/unity/Native/LllHaptics"
out="$root/unity/Assets/LaisseLeLisse/Plugins/macOS/LllHaptics.bundle"
rm -rf "$out"
mkdir -p "$out/Contents/MacOS"
cp "$src/Info.plist" "$out/Contents/Info.plist"
xcrun clang -arch arm64 -bundle -fobjc-arc -mmacosx-version-min=13.0 -framework AppKit \
  -o "$out/Contents/MacOS/LllHaptics" "$src/LllHaptics.m"
codesign --force --sign - "$out" >/dev/null 2>&1 || true
nm -gU "$out/Contents/MacOS/LllHaptics"
