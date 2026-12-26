// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary><c>anim_locomotion.bmp</c>: the clock-driven walk against the walk and run that follow the stride.</summary>
internal sealed class LocomotionSheet : IShowcaseSheet
{
    // (rig id or 0 for the hero, speed in world units per second, label): MovementSystem walks at 250 and sprints at 450.
    private static readonly (ushort RigId, float Speed, bool StrideSynced, string Label)[] s_locomotionRows =
    [
        (0, 250f, false, "Hero 250, clock"),
        (0, 125f, true, "Hero 125 (slowed)"),
        (0, 250f, true, "Hero 250 (walk)"),
        (0, 450f, true, "Hero 450 (sprint)"),
        (WorldActorCatalog.FrostWolf, 168f, true, "Wolf 168"),
        (WorldActorCatalog.FrostWolf, 260f, true, "Wolf 260 (haste)"),
    ];

    public void Draw(SheetSurface surface)
    {
        AnimationGrid.Begin(surface, s_locomotionRows.Length);
        for (int row = 0; row < s_locomotionRows.Length; row++)
        {
            (ushort rigId, float speed, bool synced, _) = s_locomotionRows[row];
            if (!AnimationGrid.TryRig(surface.Art, rigId, out CompiledVectorRig? rig))
            {
                continue;
            }

            ActorAnimationTracker tracker = new();
            for (int col = 0; col < AnimationGrid.Columns; col++)
            {
                float t = col * AnimationGrid.TransitionDt;
                LocomotionSample stride = synced
                    ? tracker.Locomote(0UL, rig, new Vector2(speed, 0f), t)
                    : new LocomotionSample("walk", t, 0f);
                Vector2 foot = AnimationGrid.CellFoot(row, col);
                surface.Geometry.FillCircle(foot + new Vector2(1f, 1f), 9f, new ColorRgba(0, 0, 0, 80), 12);
                VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot, Direction8.East, stride.Clip, stride.Time, isNormalized: false,
                    targetHeightOverride: AnimationGrid.RigHeight, layers: new RigPoseLayers { RunLean = stride.RunLean });
            }
        }

        surface.Geometry.End();
        AnimationGrid.End(surface, "LOCOMOTION AT 30 FPS: CLOCK-DRIVEN WALK VS STRIDE-SYNCED WALK / RUN", s_locomotionRows.Length,
            row => s_locomotionRows[row].Label, col => string.Create(CultureInfo.InvariantCulture, $"frame {col}"), "anim_locomotion.bmp");
    }
}
