#!/bin/bash
# Makes the deep thuds under hard hits and the toll under a knockout from Kenney's recordings in Assets/ThirdParty/Kenney.
# Usage: tools/make_weight.sh [output folder]        (needs ffmpeg)
# Everything is played slower, which makes it lower, and loses its bright part, so it adds weight without covering the hit.
# A phone plays almost nothing of that, so each thud also has a short knock higher up, from the same recording.
set -euo pipefail
cd "$(dirname "$0")/.."
source=Assets/ThirdParty/Kenney
out=${1:-Assets/Threnos/Audio}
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
silenceremove=start_periods=1:start_threshold=-45dB,bass=g=9:f=75,lowpass=f=1100,atrim=0:0.45,afade=t=out:st=0.12:d=0.33" "$work/raw.wav"
    level "$work/raw.wav" -6 "$work/thud-$number.wav"
    ffmpeg -v error -y -i "$source/$name.ogg" -ac 1 -af "aresample=$rate,asetrate=$rate*1.3,aresample=$rate,\
silenceremove=start_periods=1:start_threshold=-30dB,highpass=f=350,highpass=f=350,lowpass=f=1100,atrim=0:0.09,afade=t=out:st=0.03:d=0.06" "$work/raw.wav"
    level "$work/raw.wav" -7 "$work/knock.wav"
    ffmpeg -v error -y -i "$work/thud-$number.wav" -i "$work/knock.wav" -filter_complex \
        "[0]volume=-1.5dB[low];[low][1]amix=inputs=2:duration=first:normalize=0" -c:a pcm_s16le "$out/thud-$number.wav"
    number=$((number + 1))
done

ffmpeg -v error -y -i "$source/impactBell_heavy_000.ogg" -i "$work/thud-1.wav" -filter_complex "\
[0]aformat=channel_layouts=mono,aresample=$rate,asetrate=$rate*0.4,aresample=$rate,silenceremove=start_periods=1:start_threshold=-45dB,\
lowpass=f=1800,aecho=0.9:0.7:90|170|310:0.5|0.35|0.2,atrim=0:2,afade=t=out:st=0.5:d=1.5[bell];\
[bell][1]amix=inputs=2:duration=first:normalize=0" "$work/toll.wav"
level "$work/toll.wav" -4 "$out/toll.wav"
