// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary>
/// <c>anim_locomotion.bmp</c> and <c>anim_chase.bmp</c>: one loop of each build going about and giving chase, at its
/// true speed (prompt 340, D4 and D5).
/// </summary>
internal sealed class LocomotionSheet : IShowcaseSheet
{
    private const float Tick = 1f / 120f;

    public void Draw(SheetSurface surface)
    {
        Page(surface, chase: false, "anim_locomotion.bmp", "GOING ABOUT: ONE LOOP OF THE STRIDE AT PATROL SPEED (HERO 180)");
        Page(surface, chase: true, "anim_chase.bmp", "GIVING CHASE: ONE LOOP AT FULL SPEED (HERO 300)");
    }

    private static void Page(SheetSurface surface, bool chase, string file, string title)
    {
        FigureAnimator motion = new();
        MotionGrid.Page(surface, title, file, col => string.Create(CultureInfo.InvariantCulture, $"{col}/8"), (build, col) =>
        {
            CompiledVectorRig rig = MotionFigures.Rig(surface, build);
            ushort id = MotionGrid.Builds[build].RigId;
            float speed = chase ? MotionFigures.Speed(build) : MotionFigures.Stroll(build);
            Gait gait = id == 0 ? default : motion.GaitOf(MotionFigures.Monsters, id, rig.WorldHeight);
            return Moment(rig, speed, in gait, col);
        });
    }

    // The stride is run until it is under way, then on to the eighth of a loop the column shows.
    private static MotionGrid.Figure Moment(CompiledVectorRig rig, float speed, in Gait gait, int col)
    {
        FigureAnimator motion = new();
        LocomotionSample first = motion.Walk(0UL, rig, new Vector2(speed, 0f), 0f, in gait);
        float time = 0f;
        float walked = 0f;
        LocomotionSample last = first;
        while (walked < col / 8f && time < 4f)
        {
            time += Tick;
            LocomotionSample next = motion.Walk(0UL, rig, new Vector2(speed, 0f), time, in gait);
            _ = rig.TryGetAnimation(next.Clip, out CompiledVectorAnimation? clip);
            float step = (next.Time - last.Time) / clip!.Duration;
            walked += step < 0f ? step + 1f : step;
            last = next;
        }

        return new MotionGrid.Figure(rig, Direction8.East, last.Clip, last.Time, new RigPoseLayers { RunLean = last.RunLean, LegSwing = last.LegSwing });
    }
}
