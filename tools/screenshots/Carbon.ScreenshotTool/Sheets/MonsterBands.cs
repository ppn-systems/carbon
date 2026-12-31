// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>A band of monsters: each one idle above and attacking below, with its name and clip.</summary>
internal static class MonsterBands
{
    private const float RigHeight = 82f;
    private const float UpperIdleY = 178f;
    private const float UpperAttackY = 352f;
    private const float LowerIdleY = 500f;
    private const float LowerAttackY = 666f;

    /// <summary>Draws two bands, one above the other, on the same columns.</summary>
    public static void Draw(SheetSurface surface, ReadOnlySpan<BandMonster> upper, ReadOnlySpan<BandMonster> lower)
    {
        int columns = Math.Max(upper.Length, lower.Length);
        Band(surface, upper, columns, UpperIdleY, UpperAttackY);
        Band(surface, lower, columns, LowerIdleY, LowerAttackY);
    }

    /// <summary>Writes the names of two bands drawn by <see cref="Draw"/>.</summary>
    public static void Names(SheetSurface surface, ReadOnlySpan<BandMonster> upper, ReadOnlySpan<BandMonster> lower)
    {
        int columns = Math.Max(upper.Length, lower.Length);
        BandNames(surface, upper, columns, UpperIdleY, UpperAttackY);
        BandNames(surface, lower, columns, LowerIdleY, LowerAttackY);
    }

    // How far the ground of a slam opens on a band.
    private const float SlamRadius = 30f;

    private static float ColumnX(SheetSurface surface, int index, int columns) =>
        80f + (index * ((surface.Width - 160f) / Math.Max(1, columns - 1)));

    private static void Band(SheetSurface surface, ReadOnlySpan<BandMonster> band, int columns, float idleFootY, float attackFootY)
    {
        for (int i = 0; i < band.Length; i++)
        {
            BandMonster monster = band[i];
            if (!surface.Art.TryGetMonster(monster.ArchetypeId, out CompiledVectorRig? rig))
            {
                continue;
            }

            float cx = ColumnX(surface, i, columns);
            surface.Geometry.FillCircle(new Vector2(cx, idleFootY), 22f, new ColorRgba(24, 30, 42, 220), 16);
            VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, new Vector2(cx, idleFootY), Direction8.South, "idle", 0.25f, isNormalized: false,
                targetHeightOverride: RigHeight);
            surface.Geometry.FillCircle(new Vector2(cx, attackFootY), 22f, new ColorRgba(42, 24, 32, 220), 16);
            Attack(surface, rig, new Vector2(cx, attackFootY), monster.Way);
        }
    }

    // The strike itself: what a slam, a spell or a shot bursts into, or the claws of a blow of the body.
    private static void Attack(SheetSurface surface, CompiledVectorRig rig, Vector2 foot, BlowWay way)
    {
        (AttackKind kind, float halfAngle) = way switch
        {
            BlowWay.Slam => (AttackKind.Melee, MathF.PI),
            BlowWay.Spell => (AttackKind.Spell, 0f),
            BlowWay.Shot => (AttackKind.Projectile, 0f),
            BlowWay.Leap => (AttackKind.Leap, 0f),
            BlowWay.Swing or _ => (AttackKind.Melee, 0.9f),
        };
        AttackPhaseView view = new(kind, AttackPhase.Active, 0.5f, foot, Vector2.UnitX, SlamRadius, halfAngle,
            AttackAreaShape.Cone, PhaseSeconds: 0.2f, StrikeSeconds: 0.1f);
        StrikeBurstRenderer.DrawGround(surface.Geometry, foot, view, reduceMotion: false);
        VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot, Direction8.East, MonsterAttackAnimator.ResolveClip(rig, way), 0.55f,
            isNormalized: true, targetHeightOverride: RigHeight);
        StrikeBurstRenderer.DrawHands(surface.Geometry, foot, RigHeight, view, MonsterAttackAnimator.DrawsBow(rig), reduceMotion: false);
        if (way is BlowWay.Swing or BlowWay.Leap)
        {
            ActionVfxRenderer.DrawActionTrail(surface.Geometry, foot + new Vector2(10f, -30f), ActionAnimationKind.MonsterStrike, Vector2.UnitX, 0.52f,
                comboStep: 0);
        }
    }

    private static void BandNames(SheetSurface surface, ReadOnlySpan<BandMonster> band, int columns, float idleFootY, float attackFootY)
    {
        for (int i = 0; i < band.Length; i++)
        {
            BandMonster monster = band[i];
            float cx = ColumnX(surface, i, columns);
            surface.CentredLabel(monster.Name, cx, idleFootY + 12f, SheetColours.White, 1.0f);
            if (monster.Drop.Length > 0)
            {
                surface.CentredLabel($"Drop: {monster.Drop}", cx, idleFootY + 32f, SheetColours.Gold, 0.8f);
            }

            string clip = surface.Art.TryGetMonster(monster.ArchetypeId, out CompiledVectorRig? rig)
                ? MonsterAttackAnimator.ResolveClip(rig, monster.Way)
                : "-";
            surface.CentredLabel($"Clip: {clip}", cx, attackFootY + 6f, SheetColours.Cyan, 0.85f);
        }
    }
}
