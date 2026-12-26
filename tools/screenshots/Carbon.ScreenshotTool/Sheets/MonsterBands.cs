// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.VectorArt.Animation;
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
            VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, new Vector2(cx, attackFootY), Direction8.East, monster.AttackClip, 0.55f,
                isNormalized: true, targetHeightOverride: RigHeight);
            ActionVfxRenderer.DrawActionTrail(surface.Geometry, new Vector2(cx + 10f, attackFootY - 30f), monster.VfxKind, Vector2.UnitX, 0.52f,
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

            surface.CentredLabel($"Clip: {monster.AttackClip}", cx, attackFootY + 6f, SheetColours.Cyan, 0.85f);
        }
    }
}
