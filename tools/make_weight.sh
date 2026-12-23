#!/bin/bash
# Makes the deep thuds under hard hits and the toll under a knockout from Kenney's recordings in Assets/ThirdParty/Kenney.
# Usage: tools/make_weight.sh        (needs ffmpeg)
# Everything is played slower, which makes it lower, and loses its bright part, so it adds weight without covering the hit.
set -euo pipefail
cd "$(dirname "$0")/.."
source=Assets/ThirdParty/Kenney
out=Assets/Threnos/Audio
rate=44100

# level <file> <peak in dB>: brings the loudest point to one level
level() {
    local peak
    peak=$(ffmpeg -hide_banner -i "$1" -af volumedetect -f null - 2>&1 | sed -n 's/.*max_volume: \(.*\) dB/\1/p')
    ffmpeg -v error -y -i "$1" -af "volume=$(echo "$2 - ($peak)" | bc -l)dB" -c:a pcm_s16le "$3"
}

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

number=1
for name in impactPunch_heavy_000 impactPunch_heavy_001 impactPunch_heavy_003; do
    ffmpeg -v error -y -i "$source/$name.ogg" -ac 1 -af "aresample=$rate,asetrate=$rate*0.62,aresample=$rate,\
silenceremove=start_periods=1:start_threshold=-45dB,bass=g=9:f=75,lowpass=f=1100,atrim=0:0.45,afade=t=out:st=0.12:d=0.33" "$work/thud.wav"
    level "$work/thud.wav" -6 "$out/thud-$number.wav"
    number=$((number + 1))
done

ffmpeg -v error -y -i "$source/impactBell_heavy_000.ogg" -i "$out/thud-1.wav" -filter_complex "\
[0]aformat=channel_layouts=mono,aresample=$rate,asetrate=$rate*0.4,aresample=$rate,silenceremove=start_periods=1:start_threshold=-45dB,\
lowpass=f=1800,aecho=0.9:0.7:90|170|310:0.5|0.35|0.2,atrim=0:2,afade=t=out:st=0.5:d=1.5[bell];\
[bell][1]amix=inputs=2:duration=first:normalize=0" "$work/toll.wav"
level "$work/toll.wav" -4 "$out/toll.wav"
