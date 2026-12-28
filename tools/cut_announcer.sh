#!/usr/bin/env bash
# Trims the announcer's recordings, so each word starts the moment it is played, and makes them equally loud.
# Usage: tools/cut_announcer.sh        (needs ffmpeg and numpy)
set -euo pipefail
assets="$(cd "$(dirname "$0")/.." && pwd)/Assets"

cut() { # recording, name
  ffmpeg -v error -y -i "$assets/ThirdParty/$1" -af \
    "silenceremove=start_periods=1:start_threshold=-40dB,areverse,silenceremove=start_periods=1:start_threshold=-45dB,afade=t=in:d=0.03,areverse,loudnorm=I=-13:TP=-1:LRA=11,aresample=44100" \
    -ac 1 -c:a pcm_s16le -bitexact "$assets/Threnos/Audio/announcer-$2.wav"
}

cut Higgsfield/announcer-fight.wav fight
cut AudioCom/knockout-game-sound-effects.mp3 ko

# "K.O." is a deep voice, and a phone plays little of that. So it is made as loud on a phone as "Fight" is.
python3 - "$assets/Threnos/Audio/announcer-ko.wav" "$(dirname "$0")" <<'PYTHON'
import sys
import numpy as np
sys.path.insert(0, sys.argv[2])
from make_blows import fit, read, write
sound = read(sys.argv[1], start=1e-9)
write(__import__("pathlib").Path(sys.argv[1]), fit(np.stack([sound, sound], 1), -11.5))
PYTHON
