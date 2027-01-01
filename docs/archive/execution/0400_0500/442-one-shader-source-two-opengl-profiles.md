# 442 — One shader source, two OpenGL profiles

> **Type:** refactor
> **Scope:** `graphics/`, `app/Carbon.App.Rendering`
> **Depends on:** 439 (merged), ADR-221 D6. Prompt 441 (the folders) may run beside this one
> **Declared paths:**
> - `graphics/`, `app/Carbon.App.Rendering/`
> - `desktop/Carbon.Desktop/`, `tools/screenshots/`: only the choice of the profile and what it forces
> - `tests/graphics/`, `tests/desktop/`, `tests/shared/`, `tests/architecture/Carbon.Architecture.Tests/`, `tools/ci/test-seconds.json`
> - `ARCHITECTURE.md`, `.claude/skills/`, `docs/technical/`, `docs/art/`: only what becomes untrue
> - `docs/execution/442-one-shader-source-two-opengl-profiles.md`, `docs/archive/execution/0400_0500/`

## Context

The game draws with OpenGL 3.3 core. Phones have OpenGL ES 3.0. ADR-221 D6 lets the window choose the profile, writes the header of a shader in one place from it, and keeps the shaders to what both can do, so that a phone needs no second set of shaders.

## Findings

- Verified: eight shader stages in three files write `#version 330 core` by themselves: `BuiltinShaders` (four), `TerrainShader` (two), `CompositeShader` (two).
- Verified: `GameWindow` asks for OpenGL 3.3 core in one place.
- Verified: `Texture2D` uses `R8` with texture swizzles, which OpenGL ES 3.0 has too. `GlDebugOutput` asks for `GL_KHR_debug` before it uses it.
- To check: every OpenGL call of `graphics/` against the OpenGL ES 3.0 reference: formats and types of framebuffers, blend equations, buffer mapping, queries, enables that only the desktop has.

## Tasks

1. The profile is a value the device knows: OpenGL 3.3 core or OpenGL ES 3.0, from the window that made it. The PC asks for 3.3 core as today.
2. One place writes the header of a stage: the version, and for ES the precision of floats, integers and every sampler type in use. The sources hold no version, and a guard finds one that does.
3. Write the shaders so that one source compiles in both: no implicit conversion of an integer to a float, no function or qualifier that one of them lacks.
4. Calls and enables that only one profile has are asked of the profile in one place, not scattered.
5. The screenshot tool can be told to draw with ES, so that this is looked at here and in CI without a phone.
6. `MonitorRules` of `Carbon.Graphics.Windowing.Silk` becomes internal: the review of 439 found that nothing outside its project calls it.

## Constraints

- With 3.3 core the picture is the same pixel for pixel. Compare the screenshot tool's pictures before and after: the title, a world by day, one at night with fires, the map, water.
- With ES the same pictures differ only by rounding. Give the largest difference of a channel and how many pixels differ.
- The plausible wrong result: shaders that compile in ES on Mesa, which forgives much, and fail on a phone. Check the sources against the specification too, `highp` in the fragment stage above all: positions in the world and times lose their fraction in `mediump`.
- Another: a header put before a source that begins with an empty line or a comment, so that error messages name the wrong line.
- No shader is made longer or slower on the PC. The frame allocates nothing new, and no uniform is looked up by text on a frame.
- No new package and no compiler of shaders in the build.
- Every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `git grep "#version"` finds the one place and its tests.
- [ ] Every program of the game was compiled and linked in both profiles on a real driver (Mesa under `xvfb` will do), by a test or the tool, and the pull request names where CI runs it.
- [ ] The comparison of the pictures is in the pull request for both profiles.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A window for a phone, touch, and compressed textures.
- New effects and any change of the look.
