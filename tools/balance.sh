#!/usr/bin/env bash
# Lets the computer play every fighter against every other one and marks the pairs that are not even.
# Usage: tools/balance.sh [matches for each pair, 2000 if left out]. The table is also written to Logs/balance.md.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
version="$(awk '/^m_EditorVersion:/ {print $2}' "$root/ProjectSettings/ProjectVersion.txt")"
unity="/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity"
[ -x "$unity" ] || { echo "Unity $version is not installed." >&2; exit 2; }
if pgrep -f "Unity.*-projectPath $root( |$)" >/dev/null; then
  echo "This project is open in Unity. Use the menu Threnos > Balance Table, or close it first." >&2; exit 2
fi
mkdir -p "$root/Logs"
result="$root/Logs/balance.md"; log="$root/Logs/balance.log"
rm -f "$result"
"$unity" -batchmode -nographics -quit -projectPath "$root" -executeMethod Threnos.Editor.BalanceMenu.Run \
  -matches "${1:-2000}" -logFile "$log" || true
[ -f "$result" ] || { grep -E "error CS[0-9]+|Exception" "$log" | sort -u >&2; echo "No table. See $log" >&2; exit 1; }
cat "$result"
