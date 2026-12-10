#!/bin/sh
# Prepare an Asset Store upload of the com.onesignal.unitysdk.* packages.
#
# Used by .claude/skills/asset-store-upload/SKILL.md. Change both together.
#
#   1. Create the draft in the Publisher Portal (opened in your browser; done by hand).
#   2. Open the demo in Unity, log in to the Asset Store Uploader, refresh and expand the draft.
#   3. With --upload-all, click Upload All Packages once every package is ready.
#
# Then waits for the result in the Unity editor log and exits:
#   0  done (draft expanded, or every package uploaded)
#   1  failed (the [AssetStoreUploader] messages say why)
#   2  no result within WAIT_TIMEOUT seconds
#
# Usage:
#   ./asset-store-upload.sh [--draft-ready] [--upload-all] [--no-wait]
#   ./asset-store-upload.sh --metadata-js
#
#   --draft-ready  Skip step 1 because the draft already exists.
#   --upload-all   Upload the signed packages into the draft. Replaces the draft's package files.
#   --no-wait      Exit once Unity has the request instead of waiting for the result.
#   --metadata-js  Print a browser script that fills out every package's metadata in the
#                  draft (compatibility and release notes), then exit. Fetches the GitHub
#                  release notes once with gh. See asset-store-metadata.js.
#
# Env:
#   UNITY_PATH    Unity binary. Defaults to the Hub install matching ProjectVersion.txt.
#   PROJECT_PATH  Unity project. Defaults to this script's directory.
#   WAIT_TIMEOUT  Seconds to wait for a result. Defaults to 600, or 1500 with --upload-all.
set -eu

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
PROJECT_PATH="${PROJECT_PATH:-$SCRIPT_DIR}"
PRODUCTS_URL="https://cloud.unity.com/assetstore/publisher/products"
METHOD="App.Editor.AssetStore.AssetStoreUploaderAutomation.OpenUploaderAndLogIn"
MENU="OneSignal > Asset Store > Open Uploader and Log In"
UPLOAD_MENU="OneSignal > Asset Store > Open Uploader, Log In and Upload All"
LOG="$HOME/Library/Logs/Unity/Editor.log"
PREFIX='\[AssetStoreUploader\]'
POLL_SECONDS=5
# Unity can take a moment to show up as a process after `open`.
STARTUP_GRACE_SECONDS=60

DRAFT_READY=false
UPLOAD_ALL=false
WAIT=true
METADATA_JS=false
for arg in "$@"; do
  case "$arg" in
    --draft-ready) DRAFT_READY=true ;;
    --upload-all) UPLOAD_ALL=true ;;
    --no-wait) WAIT=false ;;
    --metadata-js) METADATA_JS=true ;;
    *) echo "Unknown option: $arg" >&2; exit 1 ;;
  esac
done

if [ "$UPLOAD_ALL" = true ]; then
  WAIT_TIMEOUT="${WAIT_TIMEOUT:-1500}"
  DONE_PATTERN="$PREFIX Upload finished:"
else
  WAIT_TIMEOUT="${WAIT_TIMEOUT:-600}"
  DONE_PATTERN="$PREFIX Expanded 'OneSignal Unity SDK'\.$"
fi
# Extended regexes: macOS grep doesn't support \| in basic ones.
FAIL_PATTERN="$PREFIX (Upload failed|Not uploading|No 'OneSignal Unity SDK' draft|Timed out|.*not found)|error CS[0-9]"

if [ "$METADATA_JS" = true ]; then
  VERSION="$(sed -n 's/^ *"version": *"\(.*\)".*/\1/p' "$SCRIPT_DIR/../../com.onesignal.unitysdk.core/package.json" | head -1)"
  printf '(%s)(%s)\n' \
    "$(grep -v '^//' "$SCRIPT_DIR/asset-store-metadata.js")" \
    "$(gh release view "$VERSION" --repo OneSignal/OneSignal-Unity-SDK --json body)"
  exit
fi

EDITOR_VERSION="$(sed -n 's/^m_EditorVersion: //p' "$PROJECT_PATH/ProjectSettings/ProjectVersion.txt")"
UNITY="${UNITY_PATH:-/Applications/Unity/Hub/Editor/$EDITOR_VERSION/Unity.app/Contents/MacOS/Unity}"
if [ ! -x "$UNITY" ]; then
  echo "Unity $EDITOR_VERSION not found at $UNITY. Install it with Unity Hub or set UNITY_PATH." >&2
  exit 1
fi
UNITY_APP="${UNITY%/Contents/MacOS/Unity}"

unity_running() {
  pgrep -if "Contents/MacOS/Unity .*-projectpath $PROJECT_PATH( |$)" >/dev/null
}

log_id() {
  stat -f %i "$LOG" 2>/dev/null || echo none
}

log_size() {
  if [ -f "$LOG" ]; then echo $(($(wc -c <"$LOG"))); else echo 0; fi
}

# Prints this run's [AssetStoreUploader] messages, with the result lines that follow them.
new_messages() {
  [ -f "$LOG" ] || return 0
  tail -c +"$((LOG_START + 1))" "$LOG" |
    grep -E -A4 "$PREFIX|error CS[0-9]" |
    grep -Ev '^(UnityEngine\.|UnityEditor\.|App\.Editor\.|\(Filename|--$|$)' || true
}

wait_for_result() {
  echo "Waiting up to ${WAIT_TIMEOUT}s for the result in $LOG..."
  elapsed=0
  while [ "$elapsed" -lt "$WAIT_TIMEOUT" ]; do
    # A newly launched editor starts a fresh log file.
    if [ "$(log_id)" != "$LOG_ID" ]; then
      LOG_ID="$(log_id)"
      LOG_START=0
    fi

    messages="$(new_messages)"
    if printf '%s\n' "$messages" | grep -Eq "$FAIL_PATTERN"; then
      printf '%s\n' "$messages"
      return 1
    fi
    if printf '%s\n' "$messages" | grep -Eq "$DONE_PATTERN"; then
      # Upload results follow on the next lines; give the log a moment to flush them.
      sleep 1
      new_messages
      return 0
    fi

    if [ "$elapsed" -ge "$STARTUP_GRACE_SECONDS" ] && ! unity_running; then
      printf '%s\n' "$messages"
      echo "Unity is no longer running." >&2
      return 1
    fi

    sleep "$POLL_SECONDS"
    elapsed=$((elapsed + POLL_SECONDS))
  done

  printf '%s\n' "$(new_messages)"
  echo "No result after ${WAIT_TIMEOUT}s. Check the Unity Console." >&2
  return 2
}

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
  echo "Continuing. Without a draft, step 2 stops with \"No 'OneSignal Unity SDK' draft\"; create it, then rerun with --draft-ready."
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

LOG_ID="$(log_id)"
LOG_START="$(log_size)"

# An open editor picks up this file within a second (see AssetStoreUploaderAutomation.cs).
if unity_running; then
  mkdir -p "$PROJECT_PATH/Temp"
  printf '%s\n' "$REQUEST" >"$PROJECT_PATH/Temp/OneSignalAssetStoreRequest"
  open "$UNITY_APP"
  echo "Sent '$REQUEST' to the Unity editor that has $PROJECT_PATH open."
else
  echo "Opening $PROJECT_PATH in Unity $EDITOR_VERSION..."
  open -n "$UNITY_APP" --args \
    -projectPath "$PROJECT_PATH" \
    -useHub -hubIPC -cloudEnvironment production \
    -executeMethod "$METHOD" "$@"
fi

if [ "$WAIT" = false ]; then
  echo "Not waiting (--no-wait). Check the Console for [AssetStoreUploader] messages, or run $MENU."
  exit 0
fi

set +e
wait_for_result
status=$?
set -e
if [ "$status" -ne 0 ]; then
  echo "To retry inside Unity, run $MENU." >&2
fi
exit "$status"
