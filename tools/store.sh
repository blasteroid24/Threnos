#!/usr/bin/env bash
# The app bundle for Google Play. Usage, in this order:
#   tools/store.sh key           once ever: makes the upload key. It asks for a new password. Back up the file and the password
#   tools/store.sh build         builds Builds/Threnos-unsigned.aab, in a copy of the project
#   tools/store.sh sign          signs it as Builds/Threnos.aab. It asks for the password
#   tools/store.sh fingerprint   shows the SHA-1 of the upload key, for Google sign-in. It asks for the password
# The key lies outside the project (THRENOS_KEY to change that). The password is typed into Java's own tools and is never stored.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
key="${THRENOS_KEY:-$HOME/Threnos-keys/threnos-upload.jks}"
copy="${THRENOS_STORE_COPY:-$HOME/Library/Caches/Threnos-store-build}"
unsigned="$root/Builds/Threnos-unsigned.aab"; signed="$root/Builds/Threnos.aab"
alias_name="threnos-upload"
version="$(awk '/^m_EditorVersion:/ {print $2}' "$root/ProjectSettings/ProjectVersion.txt")"
editor="/Applications/Unity/Hub/Editor/$version"
unity="$editor/Unity.app/Contents/MacOS/Unity"; java="$editor/PlaybackEngines/AndroidPlayer/OpenJDK/bin"
[ -x "$unity" ] && [ -x "$java/keytool" ] || { echo "Unity $version with Android support is not installed." >&2; exit 2; }
needs_key() { [ -f "$key" ] || { echo "There is no key at $key. Run: tools/store.sh key" >&2; exit 2; }; }

case "${1:-}" in
key)
  [ ! -e "$key" ] || { echo "There is a key already: $key. It is never overwritten." >&2; exit 2; }
  mkdir -p "$(dirname "$key")"; chmod 700 "$(dirname "$key")"
  "$java/keytool" -genkeypair -keystore "$key" -storetype PKCS12 -alias "$alias_name" -keyalg RSA -keysize 4096 \
    -validity 10950 -dname "CN=Threnos"
  chmod 600 "$key"
  echo "Made $key. Back up this file and its password now, outside this Mac."
  ;;
build)
  ! pgrep -f "Unity.*-projectPath $copy( |$)" >/dev/null || { echo "A build is running already." >&2; exit 2; }
  mkdir -p "$copy" "$root/Builds" "$root/Logs"
  for folder in Assets Packages ProjectSettings; do rsync -a --delete "$root/$folder/" "$copy/$folder/"; done
  [ -d "$copy/Library" ] || cp -cR "$root/Library" "$copy/Library"
  rm -f "$copy"/Library/*-lock "$unsigned"
  # Google takes every number once and only higher ones: year, month, day, hour.
  code="$(date +%y%m%d%H)"; log="$root/Logs/store-build.log"
  echo "Building version number $code. The log: $log"
  "$unity" -batchmode -nographics -quit -projectPath "$copy" -buildTarget Android \
    -executeMethod Threnos.Editor.StoreBuild.Run -storeFile "$unsigned" -storeCode "$code" -logFile "$log" \
    || { grep -E "error CS[0-9]+|Exception|What went wrong" "$log" | sort -u >&2; echo "No build. See $log" >&2; exit 1; }
  rm -rf "${unsigned%.aab}_BackUpThisFolder_ButDontShipItWithYourGame"
  ls -lh "$unsigned"; echo "Next: tools/store.sh sign"
  ;;
sign)
  needs_key; [ -f "$unsigned" ] || { echo "Nothing to sign. Run: tools/store.sh build" >&2; exit 2; }
  work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
  cp "$unsigned" "$work/app.aab"
  # Unity signs with its test key, which Google refuses. That signature goes first. 12 means there was none.
  zip -q -d "$work/app.aab" 'META-INF/*.SF' 'META-INF/*.RSA' 'META-INF/*.DSA' 'META-INF/MANIFEST.MF' >/dev/null || [ $? -eq 12 ]
  "$java/jarsigner" -keystore "$key" -sigalg SHA256withRSA -digestalg SHA-256 "$work/app.aab" "$alias_name" >/dev/null \
    || { echo "Not signed. Was the password right?" >&2; exit 1; }
  "$java/jarsigner" -verify "$work/app.aab" | grep -q "jar verified" || { echo "The signature is not valid." >&2; exit 1; }
  mv "$work/app.aab" "$signed"; ls -lh "$signed"; echo "Upload this file in Play Console."
  ;;
fingerprint)
  needs_key; "$java/keytool" -list -v -keystore "$key" -alias "$alias_name" | grep "SHA1:"
  ;;
*) sed -n '2,8p' "$0"; exit 2 ;;
esac
