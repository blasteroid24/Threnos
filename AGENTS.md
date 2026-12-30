# Threnos: rules for every contributor, human or AI

Threnos is an original 3D fighting game for Android and iOS, built in Unity. A Roblox version comes later.
Current goal: **V1: 15 finished fighters and online one-on-one fights, at random or with a friend, in three arenas, the bell foundry,
the drowned amphitheater and the night market train.** Playing against the computer, which takes a random fighter, and Practice stay. Six fighters are built:
Marrow Quill, Vesper Lune, Tamsin Rook, Bako Thorne, Isolde Kray and Oriel Dace.
Order (D157, D159): the core of online play with these six first, then the nine approved fighters in `docs/V1_PLAN.md`. Do not build a
seventh fighter before that core works, and in V1 no sixteenth fighter and no fourth arena. The screens around the fight
(intro, menu, pause, result, settings, credits, controls) are part of it. V1 also has random opponents,
a first lesson, emotes and a ladder (D184 to D189); story, outfits and a shop come after the release. The steps are in `docs/GAME_PLAN.md`.

The design lives in `docs/`, which is private and not in Git. If it is there, read `docs/README.md` first and keep it
up to date when a decision changes. If it is missing, ask; do not guess the design.

## Facts

| | |
|---|---|
| Engine | Unity 6000.7.0f1, URP. Do not upgrade Unity or packages as part of other work |
| Targets | Android and iOS, landscape, 60 FPS. Web builds are for quick playtests only |
| Input | Input System package only, never `UnityEngine.Input` |
| Tests | `tools/test.sh` (EditMode) or `tools/test.sh PlayMode`, with the project closed in Unity |
| Store | `tools/store.sh` builds and signs the bundle for Google Play. Only the owner makes the key and types its password |
| Balance | `tools/balance.sh` plays every pair of fighters, computer against computer, and marks what is not even |

## Structure

    Assets/Threnos/Scripts/Combat   Rules of the fight. Plain C#, no UnityEngine (the asmdef enforces it)
    Assets/Threnos/Scripts/Online   Two people far apart: guessing, going back, comparing. Plain C#, no UnityEngine
    Assets/Threnos/Scripts/Services Unity's online services and Google's: sign-in, rooms, relay, achievements. Nothing else may know them
    Assets/Threnos/Scripts/Game     Unity side: input, animation, camera, UI, effects, sound
    Assets/Threnos/Scripts/Editor   Editor tools
    Assets/Threnos/Data             Fighter numbers, the opponent's habits and the achievements, as JSON
    Assets/Threnos/Texts            Every word a player reads, one file per language. Code and layouts only name the key
    Assets/Threnos/Audio            Sounds, made by tools/make_sounds.py, cut_hits.py, make_specials.py,
                                    make_blows.py, make_weight.sh, make_vesper.py, make_tamsin.py, make_isolde.py,
                                    make_bako.py, make_oriel.py, make_steps.py, make_sea.py, make_train.py,
                                    make_foundry.py and cut_announcer.sh
    Assets/Threnos/Scenes           Loading, Fight (camera, light, screens) and one scene per arena and per fighter,
                                    loaded into the fight when they are needed
    Assets/Threnos/UI               Layout and style of the HUD and the screens (UI Toolkit)
    Assets/Threnos/Tests            Tests
    Assets/Settings                   URP settings
    tools/                            Command-line scripts

- `Game` may use `Combat`, `Online` and `Services`, `Services` only `Online`, `Online` only `Combat`. `Combat` uses none of them.
- A sound or effect for one frame of a move asks `side.JustReached(frame)`, not `side.Frame == frame`. Online, frames can be left out.
- Our files go in `Assets/Threnos`. Store packs and other outside assets go in `Assets/ThirdParty/<name>`, unedited.
- Create a folder when its first file needs it, not before.

## Combat rules

These keep the game fair, testable and ready for online play. Do not break them for convenience.

1. **Combat runs at a fixed 60 ticks a second,** separate from the rendered frame rate. No `Time.deltaTime`, no
   coroutines and no animation events in combat logic.
2. **Frame data decides what happens; animation only shows it.** Clips are retimed to fit the move. Swapping a clip
   must never change balance.
3. **Same inputs, same result.** Combat uses whole numbers for timing, damage and power. No `UnityEngine.Random`, no
   system clock, no Unity physics. Any random number comes from a seeded generator held in the combat state.
4. **Frames count from 1.** With 9 startup frames, the move first hits on frame 10.
5. **A move hits a target once** unless its data says otherwise.
6. **Hit-stop is counted in ticks** in combat. Never use `Time.timeScale` for it.
7. **Inputs are buffered** in combat ticks, so a button pressed slightly early still counts.
8. **Moves are data, not code.** Numbers come from JSON that Unity and Roblox can both read. Adding a normal move must
   not need a new class.
9. The opponent's mind lives in `Combat` and only presses buttons, like a player. It sees the fight late, never the
   player's buttons, and rolls its dice on a seeded generator.
10. Combat reports events ("hit landed", "mark added"). Effects, sound, camera and UI listen; they never decide results.

## C# rules

- Clear full names. `PascalCase` for types, methods and properties; `_camelCase` for private fields. One type per file.
- Private by default. Use `[SerializeField] private`, never a public field, to show something in the Inspector.
- Classes are `sealed` unless they are made for inheritance. Prefer composition.
- Small MonoBehaviours: they pass input in and show results. Put the logic in plain classes that can be tested.
- No singletons, no `GameObject.Find`, no `SendMessage`, no `Resources.Load`. Wire references in the Inspector or pass
  them in.
- Check Unity objects with `== null`, not `?.` or `??`, which skip Unity's destroyed-object check.
- Subscribe in `OnEnable`, unsubscribe in `OnDisable`.
- Fail early with a clear message on bad data. Never swallow an exception.
- No magic numbers: put tuning values in data, others in a named constant.
- Comments explain why, not what. No commented-out code. No `TODO` without a reason beside it.
- No code for features we might want later.

## Unity rules

- Commit every asset together with its `.meta` file. Move or rename assets in Unity, or move the `.meta` with them.
- Never hand-edit a scene or prefab file if the Editor can do it. Never edit `Library/`.
- Anything used twice is a prefab. Keep scenes thin.
- Test keys, buttons and readouts are for us, not players: check `DevTools.AreOn`, and give HUD elements the class
  `dev-only`. Normal builds never have them.
- Reuse one Humanoid skeleton for every fighter. Extra bones (hair, cloth) sit on top of it.
- Some calls only work inside the Editor, like `AnimationClip.SampleAnimation`. After changing how something is animated,
  drawn or loaded, check it in a real build.
- Look up animator and shader names once with `StringToHash` / `PropertyToID`.

## Performance budget (mid-range phone)

| | Limit |
|---|---|
| Whole frame | 16.6 ms, aim for 12 ms so the phone stays cool |
| Memory allocated per frame during a fight | 0 bytes |
| Fighter | 15,000 to 25,000 triangles, at most 2 materials, 2K textures |
| Draw calls | under 100 |

- No LINQ, string building or `GetComponent` in per-frame code. Pool effects, damage numbers and sounds.
- Baked light and simple shadows. Transparent effects are the main cost on phones: keep them small and short.
- Measure with the Profiler on a real phone before and after optimizing. The Editor's numbers do not count.

## Feel and accessibility

- A button press shows a response on the next tick.
- Hits are readable through pose, effect, sound and hit-stop together, never through color alone.
- Keep UI inside the phone's safe area. Touch buttons are at least 48 dp.
- Screen shake and flashes can be turned down. No fast full-screen flashing.

## Original work and licenses

- Everything in the game is ours: characters, names, moves, looks, music and sounds. Do not add or imitate characters
  or assets from other games, anime or films, not even as placeholders or in AI prompts.
- Every outside or AI-made asset gets a line in `CREDITS.md` before it is committed: source, license, and the tool and
  plan used. If commercial use is not clearly allowed, it does not go in.

## Tests

- Every combat rule has an EditMode test that checks the exact frame or number. A bug fix starts with a failing test.
- Tests do not depend on order, real time or scenes, unless they are PlayMode tests.
- Never weaken, skip or delete a test to get a pass. Say what failed.

## Git

- Work on a branch; keep `main` playable. One topic per commit: `feat: add input buffer`, `fix: ...`, `art: ...`.
- Models, textures, audio and video go through Git LFS (`.gitattributes` handles it).
- Never commit keys, passwords, signing files or `docs/`.
- Commit or push only when asked.

## Rules for AI agents

- Read the code you are about to change. Check the docs for this Unity version before using an API.
- Do what was asked, no more. Propose extra ideas instead of building them.
- **Ask before spending** credits or money (Higgsfield, Tripo, Mocai), and state the cost.
- Ask before deleting work, adding a package, or uploading files to a service.
- Never print or store API keys.

## Done means

1. It compiles with no errors and no new warnings.
2. `tools/test.sh` passes, and new rules have tests.
3. It was seen working in Play Mode, or the report says it was not.
4. `CREDITS.md` and `docs/` are up to date.
5. The report says what was checked, what was not, and what is still wrong.
