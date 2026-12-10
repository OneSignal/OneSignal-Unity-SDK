#!/bin/sh
# Open the demo in Unity and log in to the Asset Store Uploader with the Unity Hub account.
#
# Usage:
#   ./asset-store-upload.sh
#
# Env:
#   UNITY_PATH    Unity binary. Defaults to the Hub install matching ProjectVersion.txt.
#   PROJECT_PATH  Unity project. Defaults to this script's directory.
set -eu

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
PROJECT_PATH="${PROJECT_PATH:-$SCRIPT_DIR}"
METHOD="App.Editor.AssetStore.AssetStoreUploaderAutomation.OpenUploaderAndLogIn"
MENU="OneSignal > Asset Store > Open Uploader and Log In"

EDITOR_VERSION="$(sed -n 's/^m_EditorVersion: //p' "$PROJECT_PATH/ProjectSettings/ProjectVersion.txt")"
UNITY="${UNITY_PATH:-/Applications/Unity/Hub/Editor/$EDITOR_VERSION/Unity.app/Contents/MacOS/Unity}"
if [ ! -x "$UNITY" ]; then
  echo "Unity $EDITOR_VERSION not found at $UNITY. Install it with Unity Hub or set UNITY_PATH." >&2
  exit 1
fi
UNITY_APP="${UNITY%/Contents/MacOS/Unity}"

# The Uploader's "Login as <user>" button uses the Unity Hub session.
echo "Opening Unity Hub..."
open -a "Unity Hub"

if pgrep -if "Contents/MacOS/Unity .*-projectpath $PROJECT_PATH( |$)" >/dev/null; then
  echo "Unity already has $PROJECT_PATH open. Run $MENU in that Editor."
  open "$UNITY_APP"
  exit 0
fi

echo "Opening $PROJECT_PATH in Unity $EDITOR_VERSION..."
open -n "$UNITY_APP" --args \
  -projectPath "$PROJECT_PATH" \
  -useHub -hubIPC -cloudEnvironment production \
  -executeMethod "$METHOD"

echo "Unity opens the Asset Store Uploader and logs in once the project loads."
echo "Check the Console for [AssetStoreUploader] messages. To retry, run $MENU."
