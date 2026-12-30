// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS.Systems;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary><c>anim_jump.bmp</c>: a jump stepped through <see cref="JumpMotionTracker"/> at 120 Hz, landing squash included.</summary>
internal sealed class JumpSheet : IShowcaseSheet
{
    // (rig id or 0 for the hero, facing, label).
    private static readonly (ushort RigId, Direction8 Facing, string Label)[] s_jumpRows =
    [
        (0, Direction8.East, "Hero, side"),
        (0, Direction8.South, "Hero, front"),
        (WorldActorCatalog.FrostWolf, Direction8.East, "Frost Wolf"),
    ];

    private static float Age(int col) => col * 0.09f;

    public void Draw(SheetSurface surface)
    {
        AnimationGrid.Begin(surface, s_jumpRows.Length, AnimationGrid.JumpSlots);
        JumpDustVfx dust = new();
        for (int row = 0; row < s_jumpRows.Length; row++)
        {
            (ushort rigId, Direction8 facing, _) = s_jumpRows[row];
            if (!AnimationGrid.TryRig(surface.Art, rigId, out CompiledVectorRig? rig))
            {
                continue;
            }

            JumpMotionTracker tracker = new();
            int col = 0;
            int steps = (int)MathF.Ceiling(Age(AnimationGrid.Columns - 1) / AnimationGrid.FrameDt);
            for (int frame = 0; frame <= steps && col < AnimationGrid.Columns; frame++)
            {
                float t = frame * AnimationGrid.FrameDt;
                float height = t < JumpSystem.DefaultDurationSeconds
                    ? JumpSystem.EvaluateArcHeight(t / JumpSystem.DefaultDurationSeconds, JumpSystem.DefaultPeakHeight)
                    : 0f;
                Vector2 foot = AnimationGrid.CellFoot(row * AnimationGrid.JumpSlots, col) + new Vector2(0f,
                    (AnimationGrid.JumpSlots - 1) * AnimationGrid.RowHeight / AnimationGrid.Zoom);
                JumpVisualState pose = tracker.Sample(1UL, height, t, foot, 7f, isWater: false, suppressArmPose: false, dust);
                if (t + (AnimationGrid.FrameDt * 0.5f) < Age(col))
                {
                    continue;
                }

                // Rigs are drawn at sheet scale, so the world jump height is scaled the same way.
                float lift = height * AnimationGrid.RigHeight / MathF.Max(1f, rig.WorldHeight);
                surface.Geometry.FillCircle(foot + new Vector2(1f, 1f), 9f * (1f - (0.4f * height / JumpSystem.DefaultPeakHeight)), new ColorRgba(0,
                    0, 0, 80), 12);
                VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot - new Vector2(0f, lift), facing, "idle", 0.3f, isNormalized: false,
                    targetHeightOverride: AnimationGrid.RigHeight, jumpPose: pose);
                col++;
            }
        }

        surface.Geometry.End();
        AnimationGrid.End(surface, "JUMP: TAKE-OFF AT 0 MS, 120 HZ", s_jumpRows.Length, row => s_jumpRows[row].Label,
            col => string.Create(CultureInfo.InvariantCulture, $"{Age(col) * 1000f:0} ms"), "anim_jump.bmp", AnimationGrid.JumpSlots);
    }
}
