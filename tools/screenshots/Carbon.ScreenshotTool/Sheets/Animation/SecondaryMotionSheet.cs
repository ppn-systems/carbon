// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary><c>anim_secondary.bmp</c>: capes, tails and robes on their springs, against the same walk without them.</summary>
internal sealed class SecondaryMotionSheet : IShowcaseSheet
{
    // (rig id or 0 for the hero, springs on, label): walk, then stop at StopTime.
    private static readonly (ushort RigId, bool Springs, string Label)[] s_secondaryRows =
    [
        (0, false, "Hero, no spring"),
        (0, true, "Hero, cape spring"),
        (WorldActorCatalog.FrostWolf, false, "Wolf, no spring"),
        (WorldActorCatalog.FrostWolf, true, "Wolf, tail spring"),
        (WorldActorCatalog.AshWraith, false, "Wraith, no spring"),
        (WorldActorCatalog.AshWraith, true, "Wraith, robe spring"),
    ];

    private const float StopTime = 0.5f;

    private static float Age(int col) => 0.3f + (col * 0.06f);

    public void Draw(SheetSurface surface)
    {
        AnimationGrid.Begin(surface, s_secondaryRows.Length);
        for (int row = 0; row < s_secondaryRows.Length; row++)
        {
            (ushort rigId, bool springs, _) = s_secondaryRows[row];
            if (!AnimationGrid.TryRig(surface.Art, rigId, out CompiledVectorRig? rig) || !rig.TryGetAnimation("walk",
                out CompiledVectorAnimation? walk))
            {
                continue;
            }

            float speed = Stride.Of(walk, rig) / walk.Duration;
            FigureAnimator tracker = new();
            int col = 0;
            int steps = (int)MathF.Ceiling(Age(AnimationGrid.Columns - 1) / AnimationGrid.FrameDt);
            for (int frame = 0; frame <= steps && col < AnimationGrid.Columns; frame++)
            {
                float t = frame * AnimationGrid.FrameDt;
                Vector2 velocity = t < StopTime ? new Vector2(speed, 0f) : Vector2.Zero;
                LocomotionSample stride = tracker.Walk(1UL, rig, velocity, t);
                RigPoseLayers spring = tracker.Swing(1UL, rig, velocity.X, t);
                if (t + (AnimationGrid.FrameDt * 0.5f) < Age(col))
                {
                    continue;
                }

                bool moving = t < StopTime;
                Vector2 foot = AnimationGrid.CellFoot(row, col);
                surface.Geometry.FillCircle(foot + new Vector2(1f, 1f), 9f, new ColorRgba(0, 0, 0, 80), 12);
                // The hero wears the iron chestplate, whose cape hangs from the Cape bone.
                VisualEquipmentLoadout gear = rigId == 0 ? new VisualEquipmentLoadout(0, ShippedItems.IronChestplate, 0, 0, 0, 0) : default;
                VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot, Direction8.East, moving ? stride.Clip : "idle", moving ? stride.Time
                    : t, isNormalized: false,
                    targetHeightOverride: AnimationGrid.RigHeight, equipment: gear, art: surface.Art, layers: springs ? spring : default);
                col++;
            }
        }

        surface.Geometry.End();
        AnimationGrid.End(surface, "SECONDARY MOTION: WALK, STOP AT 500 MS", s_secondaryRows.Length, row => s_secondaryRows[row].Label,
            col => string.Create(CultureInfo.InvariantCulture, $"{Age(col) * 1000f:0} ms"), "anim_secondary.bmp");
    }
}
