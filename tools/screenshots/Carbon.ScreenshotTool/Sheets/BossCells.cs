// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>The poses of one boss row: idle views, walk, signature attack, hurt recoil, death and the enrage aura.</summary>
internal static class BossCells
{
    private const float RigScale = 1.9f; // rigs drawn at worldHeight x RigScale so relative boss sizes stay honest

    public static readonly string[] Columns = ["IDLE S", "IDLE E", "IDLE N", "WALK", "SIGNATURE", "HURT", "DEATH", "ENRAGED"];

    public static float SheetRadius(in BossEntry boss) => MathF.Min(68f, boss.Blow.Radius * RigScale * 0.5f);

    public static Vector2 SignatureTarget(Vector2 foot, AttackKind kind, float radius) =>
        kind == AttackKind.Spell ? foot + new Vector2(MathF.Min(40f, radius * 0.5f), -30f) : foot + new Vector2(radius, -10f);

    public static void Draw(GeometryBatch geom, CompiledVectorRig rig, int col, Vector2 foot, in BossEntry boss)
    {
        float height = rig.WorldHeight * RigScale;
        float radius = SheetRadius(in boss);
        switch (col)
        {
            case 0:
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.South, "idle", 0.3f, isNormalized: false, targetHeightOverride: height);
                break;
            case 1:
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.East, "idle", 0.6f, isNormalized: false, targetHeightOverride: height);
                break;
            case 2:
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.North, "idle", 0.9f, isNormalized: false, targetHeightOverride: height);
                break;
            case 3:
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.East, "walk", 0.2f, isNormalized: true, targetHeightOverride: height);
                break;
            case 4:
                {
                    Vector2 target = SignatureTarget(foot, boss.Blow.Kind, radius);
                    AttackPhaseView view = new(boss.Blow.Kind, AttackPhase.Windup, 0.85f, target, Vector2.UnitX, radius,
                        boss.Blow.HalfAngleDeg * (MathF.PI / 180f), boss.Blow.Shape);
                    string clip = MonsterAttackAnimator.ResolveClip(rig, view.Way);
                    AttackPhaseMarks marks = rig.TryGetAnimation(clip, out CompiledVectorAnimation? anim) ? anim.PhaseMarks
                        : AttackPhaseMarks.Default;
                    AttackTelegraphRenderer.Draw(geom, foot, view, 1.3f);
                    VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.East, clip, MonsterAttackAnimator.ToClipTime(AttackPhase.Active,
                        0.2f, in marks),
                        isNormalized: true, targetHeightOverride: height);
                    break;
                }

            case 5:
                {
                    // Same recoil the world renderer applies: bosses take 40% amplitude.
                    (float offset, Vector2 stretch) = MonsterHurtPose.Sample(0.05f, 0.4f);
                    VectorRigRenderer.DrawEntityRig(geom, rig, foot + new Vector2(-offset, 0f), Direction8.East, "idle", 0.3f, isNormalized: false,
                        targetHeightOverride: height, hitFlash: 0.7f, extraStretch: stretch);
                    break;
                }

            case 6:
                {
                    MonsterDeathTimeline timeline = MonsterDeathTimeline.For(MonsterRank.Boss, low: false);
                    MonsterDeathFrame fallen = MonsterDeathPose.Sample(timeline.FadeSeconds, rig.DeathStyle, in timeline, reduceMotion: false);
                    VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.East, "idle", 0.3f, isNormalized: false, targetHeightOverride: height,
                        opacity: fallen.Opacity, squashY: fallen.Scale.Y,
                        extraStretch: new Vector2(fallen.Scale.X, 1f),
                        layers: new RigPoseLayers { Fall = FallPose.Of(rig, Vector2.UnitX, -Vector2.UnitX, fallen.Fall) });
                    break;
                }

            default:
                // With a pixel size set the sheet shows the flames and tagged shapes of the presets above Low.
                geom.MinLineThickness = RigScale;
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.South, "idle", 0.5f, isNormalized: false, targetHeightOverride: height,
                    overlays: RigOverlay.Rage | RigOverlay.HostileEyes | RigOverlay.EliteCrown, overlayTime: 0.35f);
                geom.MinLineThickness = 0f;
                break;
        }
    }
}
