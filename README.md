# Threnos

An original 3D fighting game for Android and iOS, built in Unity 6000.7.0f1 with URP.

**Status:** a white training room where the first fighter, Marrow Quill, has seven normal moves, three
specials and a finisher. It plays with a keyboard or on a touch screen. The dummy is a placeholder.

## Open it

1. Install Unity 6000.7.0f1 and Git LFS.
2. Add this folder in Unity Hub and open it.
3. Open `Assets/Threnos/Scenes/TrainingRoom.unity`.

## Play it on an Android phone

1. On the phone, turn on USB debugging in the developer options, then connect it by cable.
2. In Unity, open **File > Build Profiles**, choose **Android** and press **Switch Platform**.
3. Press **Build And Run** and save the app in `Builds/`, which Git ignores.

The touch controls appear by themselves.

## Test it

    tools/test.sh

Close the project in Unity first. Results are written to `Logs/`.

Rules for working on the project are in [AGENTS.md](AGENTS.md). Asset sources and licenses are in
[CREDITS.md](CREDITS.md).
