# Threnos

@AGENTS.md

The rules above apply to all work here. This file only adds what is specific to Claude Code.

- Start with `docs/README.md` for the design, then `docs/ROADMAP.md` for the current step.
- **Unity:** use the `unity` CLI or `tools/test.sh`. Check whether the Editor has the project open first; two copies
  cannot use it at once.
- **Blender:** models and animation cleanup go through the Blender MCP. Tripo runs there too, since its credits are on
  the key saved in Blender, not on the `tripo` CLI.
- **Higgsfield:** use the `higgsfield` CLI, not the claude.ai connector (different account). Run
  `higgsfield generate cost` and get a yes before generating.
- **Mocai:** a Blender add-on, not an MCP. Watch each video before sending it; the free plan is 1 minute a month and
  takes are deleted after 7 days.
