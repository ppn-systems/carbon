// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary>
/// <c>anim_weight_start.bmp</c>, <c>anim_weight_stop.bmp</c> and <c>anim_weight_turn.bmp</c>: each build setting off,
/// pulling up and turning round (prompt 340, D3), eight moments 40 ms apart.
/// </summary>
internal sealed class BodyWeightSheet : IShowcaseSheet
{
    private const float Tick = 1f / 120f;
    private const float Step = 0.04f;

    private enum Change
    {
        Start,
        Stop,
        Turn,
    }

    public void Draw(SheetSurface surface)
    {
        Page(surface, Change.Start, "anim_weight_start.bmp", "SETTING OFF EASTWARD");
        Page(surface, Change.Stop, "anim_weight_stop.bmp", "PULLING UP");
        Page(surface, Change.Turn, "anim_weight_turn.bmp", "TURNING ROUND, EAST TO WEST");
    }

    private static void Page(SheetSurface surface, Change change, string file, string title) =>
        MotionGrid.Page(surface, title, file, col => string.Create(CultureInfo.InvariantCulture, $"{col * 40} ms"), (build, col) =>
            Moment(MotionFigures.Rig(surface, build), MotionFigures.Stroll(build), change, col * Step));

    // Plays the change from a second before it to the moment asked for, the way the world asks frame by frame.
    private static MotionGrid.Figure Moment(CompiledVectorRig rig, float speed, Change change, float after)
    {
        FigureAnimator motion = new();
        MotionGrid.Figure figure = default;
        for (float time = -1f; time <= after + (Tick * 0.5f); time += Tick)
        {
            bool changed = time > 0f;
            Vector2 velocity = change switch
            {
                Change.Start => changed ? new Vector2(speed, 0f) : Vector2.Zero,
                Change.Stop => changed ? Vector2.Zero : new Vector2(speed, 0f),
                Change.Turn => new Vector2(changed ? -speed : speed, 0f),
                _ => throw new ArgumentOutOfRangeException(nameof(change)),
            };
            bool moving = velocity != Vector2.Zero;
            Vector2 heading = moving ? velocity : new Vector2(1f, 0f);
            float clock = time + 1f;
            Direction8 facing = motion.Face(0UL, heading, false, false, clock);
            LocomotionSample stride = moving
                ? motion.Walk(0UL, rig, velocity, clock)
                : new LocomotionSample("idle", clock, 0f);
            RigPoseLayers bear = motion.Bear(new Stance(0UL, rig, velocity, clock) { OnFoot = true, Idle = !moving });
            figure = new MotionGrid.Figure(rig, facing, stride.Clip, stride.Time, bear with { LegSwing = stride.LegSwing, RunLean = stride.RunLean });
        }

        return figure;
    }
}
