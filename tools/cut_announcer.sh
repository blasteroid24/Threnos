#!/usr/bin/env bash
# Trims the announcer's recordings, so each word starts the moment it is played, and makes them equally loud.
# Usage: tools/cut_announcer.sh        (needs ffmpeg)
set -euo pipefail
assets="$(cd "$(dirname "$0")/.." && pwd)/Assets"
for word in fight ko; do
  ffmpeg -v error -y -i "$assets/ThirdParty/Higgsfield/announcer-$word.wav" -af \
    "silenceremove=start_periods=1:start_threshold=-40dB,areverse,silenceremove=start_periods=1:start_threshold=-45dB,afade=t=in:d=0.03,areverse,loudnorm=I=-13:TP=-1:LRA=11,aresample=44100" \
    -ac 1 -c:a pcm_s16le -bitexact "$assets/Threnos/Audio/announcer-$word.wav"
done
