# ADR-063: Rig Animation Layering Model

- **Date**: 2026-12-06
- **Status**: Accepted
- **Amended by**: [ADR-179](ADR-179-bodies-that-move-well.md) (builds, one pose class, weight, turns, feet, running, waiting)
- **Scope**: `desktop/Carbon.Desktop.Rendering` (VectorArt, World), `resources/art` rigs. Client presentation only.
- **Extends**: [ADR-005](ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md) (declarative `.cvg.json` rigs)

## Context

A rig pose came from one clip sampled at one time (`CompiledVectorRig.EvaluatePose`). Every state switch (idle to
walk, walk to attack, attack to idle) popped to the new pose, walk cycles ran on the wall clock whatever the actor's
speed, hit reactions were a whole-rig offset for monsters only (`WorldActorRenderer`), and cape and tail bones moved only
when a clip keyed them. Fixing these needs per-actor state and more than one pose per draw, which the renderer did not
have.

## Decision

- **D1 — Pose layers.** A draw composes, in order: the base clip; a cross-fade from the previous clip's held pose; an
  additive hurt pose; spring offsets on the Cape and Tail bones; a procedural run lean (whole-rig tilt). The layers are
  one value type, `RigPoseLayers`, passed to `VectorRigRenderer.DrawEntityRig`. Its default adds nothing, so callers
  without actor state (showcase sheets, portraits) draw the base clip as before.
- **D2 — Per-actor state on the client.** `ActorAnimStateTracker` keeps one struct per network id (last clip and time,
  cross-fade source, stride phase and smoothed speed, two springs). It lives in a dictionary of structs, is pruned when
  an actor is not drawn for 4 s, and allocates nothing in steady state. Clip lookups resolve to cached clip references.
- **D3 — Cross-fade.** A clip switch fades the previous clip's held pose out over the new clip's `blendIn` (data;
  default 0.1 s for loops, 0.04 s for one-shots so attack contact frames stay on time). An attack cut before the end of
  its active window snaps instead, so a new swing starts on the server's beat (ADR-013 phases stay authoritative).
- **D4 — Stride sync.** Walk and run advance by distance moved over the clip's `strideLength` (fallback 2.5 × rig
  height). Above 1.3 × the walk speed a rig plays `run` if it has one, otherwise it leans forward.
- **D5 — Additive hurt.** After a hit the rig's optional `hurt` clip (first key = peak delta) or a procedural pose is
  added with the existing `MonsterHurtPose` weight curve, on monsters and players; at 30 % while a monster's attack
  phase runs. The direction is the facing; no attacker position is sent.
- **D6 — Secondary motion.** Rigs opt in with `"secondary": {"cape" | "tail": {stiffness, damping, velocityGain}}`. A
  damped spring integrates in fixed 1/120 s steps with the remainder carried, so the result does not depend on frame rate.
- **D7 — More rig data, same format.** New optional rig and clip fields: `blendIn`, `strideLength`, `wrist`,
  `secondary`, `deathStyle`, `meleeClip`, `windupTremble`, `skillClips`; eases `back` and `hold`. Every field is
  optional with the old behaviour as its default, so rigs written in the previous format load unchanged.

## Alternatives Considered

- **Bone hierarchy, IK or foot planting** — at 20-30 px on screen the gain is invisible, and it breaks the fixed
  11-bone set that every rig and overlay depends on.
- **Blend trees or a state-machine asset** — more machinery than five fixed layers need.
- **Root motion from data driving the server position** — breaks server authority; only visual offsets are allowed.
- **Per-frame random shakes** — non-deterministic captures; the tremble and springs are driven by the render clock.

## Consequences

- No wire, server or save change; the layers are client presentation.
- `RigDetailTests` keyframe baselines are re-captured when clips change on purpose.
- The showcase gains pages for transitions, locomotion, walk cycles, hurt, death, jump, secondary motion and skills
  (`tools/screenshots/filmstrip.sh`).
