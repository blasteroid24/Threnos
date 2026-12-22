#!/usr/bin/env bash
# Runs the project's tests without opening the Editor window.
# Usage: tools/test.sh [EditMode|PlayMode]
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
platform="${1:-EditMode}"
version="$(awk '/^m_EditorVersion:/ {print $2}' "$root/ProjectSettings/ProjectVersion.txt")"
unity="/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity"
[ -x "$unity" ] || { echo "Unity $version is not installed." >&2; exit 2; }
if pgrep -f "Unity.*-projectPath $root( |$)" >/dev/null; then
  echo "This project is open in Unity. Use Window > General > Test Runner, or close it first." >&2; exit 2
fi
mkdir -p "$root/Logs"
results="$root/Logs/tests-$platform.xml"; log="$root/Logs/tests-$platform.log"
rm -f "$results"
status=0
"$unity" -runTests -batchmode -nographics -projectPath "$root" -testPlatform "$platform" \
  -testResults "$results" -logFile "$log" || status=$?
grep -E "error CS[0-9]+" "$log" | sort -u || true
if [ ! -f "$results" ]; then echo "No test results. See $log" >&2; exit 1; fi
grep -oE '<test-run [^>]*' "$results" | grep -oE '(total|passed|failed|skipped)="[0-9]+"' | tr '\n' ' '; echo
grep -oE '<test-case [^>]*result="Failed"[^>]*' "$results" | grep -oE 'fullname="[^"]*"' || true
exit "$status"
