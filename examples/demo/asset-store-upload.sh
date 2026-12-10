#!/bin/sh
# Prepare an Asset Store upload of the com.onesignal.unitysdk.* packages.
#
# Used by .claude/skills/asset-store-upload/SKILL.md. Change both together.
#
#   1. Create the draft in the Publisher Portal (opened in your browser; done by hand).
#   2. Open the demo in Unity, log in to the Asset Store Uploader, refresh and expand the draft.
#   3. With --upload-all, click Upload All Packages once every package is ready.
#
# Usage:
#   ./asset-store-upload.sh [--draft-ready] [--upload-all]
#
#   --draft-ready  Skip step 1 because the draft already exists.
#   --upload-all   Upload the signed packages into the draft. Replaces the draft's package files.
#
# Env:
#   UNITY_PATH    Unity binary. Defaults to the Hub install matching ProjectVersion.txt.
#   PROJECT_PATH  Unity project. Defaults to this script's directory.
set -eu

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
PROJECT_PATH="${PROJECT_PATH:-$SCRIPT_DIR}"
PRODUCTS_URL="https://cloud.unity.com/assetstore/publisher/products"
METHOD="App.Editor.AssetStore.AssetStoreUploaderAutomation.OpenUploaderAndLogIn"
MENU="OneSignal > Asset Store > Open Uploader and Log In"
UPLOAD_MENU="OneSignal > Asset Store > Open Uploader, Log In and Upload All"

DRAFT_READY=false
UPLOAD_ALL=false
for arg in "$@"; do
  case "$arg" in
    --draft-ready) DRAFT_READY=true ;;
    --upload-all) UPLOAD_ALL=true ;;
    *) echo "Unknown option: $arg" >&2; exit 1 ;;
  esac
done

EDITOR_VERSION="$(sed -n 's/^m_EditorVersion: //p' "$PROJECT_PATH/ProjectSettings/ProjectVersion.txt")"
UNITY="${UNITY_PATH:-/Applications/Unity/Hub/Editor/$EDITOR_VERSION/Unity.app/Contents/MacOS/Unity}"
if [ ! -x "$UNITY" ]; then
  echo "Unity $EDITOR_VERSION not found at $UNITY. Install it with Unity Hub or set UNITY_PATH." >&2
  exit 1
fi
UNITY_APP="${UNITY%/Contents/MacOS/Unity}"

echo "== 1. Create the draft in the Publisher Portal"
if [ "$DRAFT_READY" = true ]; then
  echo "Skipped (--draft-ready)."
else
  open "$PRODUCTS_URL"
  cat <<EOF
Opened $PRODUCTS_URL in your browser.
  - Sign in if needed. The account menu should read "OneSignal AS Publisher".
  - If the Draft tab count is above 0, the draft already exists.
  - Otherwise open "OneSignal Unity SDK" and click "Create Draft to Edit" (not "Deprecate Product").
  - Check each package's version. If all three already show the release version, you can skip the upload.
EOF
  if [ -t 0 ]; then
    printf 'Press Enter once the draft exists...'
    read -r _
  else
    echo "Not interactive; continuing. Rerun with --draft-ready once the draft exists." >&2
  fi
fi

echo "== 2. Open the Uploader, log in, refresh and expand the draft"
# The Uploader's "Login as <user>" button uses the Unity Hub session.
open -a "Unity Hub"

if [ "$UPLOAD_ALL" = true ]; then
  echo "== 3. Upload All Packages (after login)"
  MENU="$UPLOAD_MENU"
  REQUEST="upload-all"
  set -- -oneSignalUploadAll
else
  REQUEST="log-in"
  set --
fi

# An open editor picks up this file within a second (see AssetStoreUploaderAutomation.cs).
if pgrep -if "Contents/MacOS/Unity .*-projectpath $PROJECT_PATH( |$)" >/dev/null; then
  mkdir -p "$PROJECT_PATH/Temp"
  printf '%s\n' "$REQUEST" > "$PROJECT_PATH/Temp/OneSignalAssetStoreRequest"
  open "$UNITY_APP"
  echo "Sent '$REQUEST' to the Unity editor that has $PROJECT_PATH open."
  echo "Check the Console for [AssetStoreUploader] messages. If nothing happens, run $MENU."
  exit 0
fi

echo "Opening $PROJECT_PATH in Unity $EDITOR_VERSION..."
open -n "$UNITY_APP" --args \
  -projectPath "$PROJECT_PATH" \
  -useHub -hubIPC -cloudEnvironment production \
  -executeMethod "$METHOD" "$@"

if [ "$UPLOAD_ALL" = true ]; then
  echo "Unity opens the Asset Store Uploader, logs in, refreshes, expands the draft and uploads all packages once the project loads."
else
  echo "Unity opens the Asset Store Uploader, logs in, refreshes and expands the draft once the project loads."
fi
echo "Check the Console for [AssetStoreUploader] messages. To retry, run $MENU."
