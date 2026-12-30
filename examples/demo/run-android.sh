#!/bin/sh
# Build the OneSignal Unity demo APK and install it on a running emulator.
#
# Usage:
#   ./run-android.sh [--no-install] [--install-only]
set -eu

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"

# Package Manager only downloads the publishing tools for a Unity Hub session, which batch mode
# doesn't have. Build without them and restore the package files when the script exits.
drop_publishing_tools() {
  PACKAGES_BACKUP="$(mktemp -d)"
  cp "$SCRIPT_DIR/Packages/manifest.json" "$SCRIPT_DIR/Packages/packages-lock.json" "$PACKAGES_BACKUP/"
  trap 'cp "$PACKAGES_BACKUP"/*.json "$SCRIPT_DIR/Packages/"; rm -rf "$PACKAGES_BACKUP"' EXIT
  python3 - "$SCRIPT_DIR/Packages/manifest.json" <<'PY'
import json
import sys

path = sys.argv[1]
with open(path) as f:
    manifest = json.load(f)
manifest["dependencies"].pop("com.unity.upm-publishing-tools", None)
with open(path, "w") as f:
    f.write(json.dumps(manifest, indent=2) + "\n")
PY
}

# Auto-detect newest Unity 6000.x install under the Hub, unless UNITY_PATH is set.
find_unity() {
  if [ -n "${UNITY_PATH:-}" ]; then
    echo "$UNITY_PATH"
    return
  fi
  for d in $(ls -1 /Applications/Unity/Hub/Editor 2>/dev/null | sort -rV); do
    BIN="/Applications/Unity/Hub/Editor/$d/Unity.app/Contents/MacOS/Unity"
    [ -x "$BIN" ] && echo "$BIN" && return
  done
}
UNITY="$(find_unity)"

# Resolve adb in this order: $ADB, $ANDROID_HOME/platform-tools, ~/Library/Android/sdk,
# `which adb`, then Unity's bundled Android SDK.
find_adb() {
  if [ -n "${ADB:-}" ] && [ -x "$ADB" ]; then echo "$ADB"; return; fi
  for CANDIDATE in \
    "${ANDROID_HOME:-}/platform-tools/adb" \
    "${ANDROID_SDK_ROOT:-}/platform-tools/adb" \
    "$HOME/Library/Android/sdk/platform-tools/adb"; do
    [ -x "$CANDIDATE" ] && echo "$CANDIDATE" && return
  done
  if command -v adb >/dev/null 2>&1; then command -v adb; return; fi
  if [ -n "$UNITY" ]; then
    UNITY_DIR=$(dirname "$(dirname "$(dirname "$(dirname "$UNITY")")")")
    CANDIDATE="$UNITY_DIR/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb"
    [ -x "$CANDIDATE" ] && echo "$CANDIDATE" && return
  fi
}
ADB="$(find_adb)"

OUTPUT="$SCRIPT_DIR/Build/Android/onesignal-demo.apk"
LOG="$SCRIPT_DIR/Build/build-android.log"
APP_BUNDLE_ID="com.onesignal.example"
APP_ACTIVITY="com.unity3d.player.UnityPlayerActivity"
INSTALL=true
SKIP_BUILD=false

for arg in "$@"; do
  case "$arg" in
    --no-install)   INSTALL=false ;;
    --install-only) SKIP_BUILD=true ;;
  esac
done

pick_emulator() {
  [ -z "$ADB" ] && echo "adb not found. Set ADB or ANDROID_HOME to your Android SDK." && exit 1
  LIST=$("$ADB" devices | awk '/emulator-[0-9]+[[:space:]]+device/{print $1}')
  COUNT=$(printf '%s\n' "$LIST" | grep -c . || true)

  [ "$COUNT" -eq 0 ] && echo "No running emulators found." && exit 1
  [ "$COUNT" -eq 1 ] && EMULATOR="$LIST" && return

  echo "Multiple emulators running — pick one:"
  i=1
  printf '%s\n' "$LIST" | while IFS= read -r S; do
    NAME=$("$ADB" -s "$S" emu avd name 2>/dev/null | head -1 | tr -d '\r')
    printf "  [%d] %s  (%s)\n" "$i" "$S" "$NAME"
    i=$((i + 1))
  done
  printf "Choice [1-%d]: " "$COUNT"
  read -r CHOICE
  EMULATOR=$(printf '%s\n' "$LIST" | sed -n "${CHOICE}p")
  [ -z "$EMULATOR" ] && echo "Invalid choice." && exit 1
}

EMULATOR=""
[ "$INSTALL" = true ] && pick_emulator && echo "Target: $EMULATOR" && echo ""

if [ "$SKIP_BUILD" = true ]; then
  [ ! -f "$OUTPUT" ] && echo "No existing build. Run without --install-only first." && exit 1
  echo "Skipping build, using existing $(du -sh "$OUTPUT" | awk '{print $1}') APK"
else
  [ ! -x "$UNITY" ] && echo "Unity not found at $UNITY — set UNITY_PATH" && exit 1
  mkdir -p "$SCRIPT_DIR/Build/Android"
  echo "Building APK (ARM64 / IL2CPP)..."
  echo "Log: $LOG"
  echo ""

  drop_publishing_tools
  START=$(date +%s)
  "$UNITY" -batchmode -nographics -quit -buildTarget Android \
    -projectPath "$SCRIPT_DIR" -executeMethod BuildScript.BuildAndroidEmulator \
    -logFile "$LOG"
  ELAPSED=$(( $(date +%s) - START ))

  [ ! -f "$OUTPUT" ] && echo "Build failed after $((ELAPSED/60))m $((ELAPSED%60))s. Check $LOG" && exit 1
  echo "Build complete in $((ELAPSED/60))m $((ELAPSED%60))s — $(du -sh "$OUTPUT" | awk '{print $1}')  $OUTPUT"
fi

# The other SDK demos share this app ID but use different debug keys, and Android won't install over them.
install_apk() {
  if RESULT=$("$ADB" -s "$EMULATOR" install -r "$OUTPUT" 2>&1); then
    echo "$RESULT"
    return
  fi
  echo "$RESULT"
  case "$RESULT" in
    *INSTALL_FAILED_UPDATE_INCOMPATIBLE*) ;;
    *) exit 1 ;;
  esac
  echo "Removing the installed $APP_BUNDLE_ID (signed with a different key) and retrying..."
  "$ADB" -s "$EMULATOR" uninstall "$APP_BUNDLE_ID"
  "$ADB" -s "$EMULATOR" install "$OUTPUT"
}

# Show OneSignal, demo and crash logs, without Android's own logs or Unity's engine setup.
show_logs() {
  "$ADB" -s "$EMULATOR" logcat --pid="$1" \
    OneSignal:V Unity:V IL2CPP:E CRASH:V AndroidRuntime:E '*:F' \
    | grep --line-buffered -vE \
      -e ' Unity +: (Context Type|MemoryManager|SystemInfo|ApplicationInfo|Built from|Device Model|Company Name|Product Name)' \
      -e ' Unity +: *$'
}

if [ "$INSTALL" = true ] && [ -n "$EMULATOR" ]; then
  "$ADB" start-server >/dev/null 2>&1
  "$ADB" -s "$EMULATOR" wait-for-device
  echo "Installing on $EMULATOR..."
  # Android 17 relaunches an app that is open while it's updated, which can close the one started below.
  "$ADB" -s "$EMULATOR" shell am force-stop "$APP_BUNDLE_ID"
  install_apk
  "$ADB" -s "$EMULATOR" shell am start -W -n "$APP_BUNDLE_ID/$APP_ACTIVITY"

  APP_PID=$("$ADB" -s "$EMULATOR" shell pidof -s "$APP_BUNDLE_ID" | tr -d '\r')
  [ -z "$APP_PID" ] && echo "App launched, but its process could not be found." && exit 1

  echo "Console attached (press Ctrl-C to detach)..."
  show_logs "$APP_PID"
fi
