// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Fishing.Painters;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>Slack while waiting, taut and trembling with a fish, loose when the cast ends.</summary>
internal static class CastLine
{
    private const float SlackBase = 7f;
    private const float SlackShare = 0.12f;
    private const float SlackMost = 24f;
    private const float ShakeUnits = 1.6f;
    private const float ShakeRadians = 46f;

    /// <summary>Gets the line of a moment, to a float or a fish.</summary>
    /// <param name="scene">The cast.</param>
    /// <param name="tip">The rod's tip.</param>
    /// <param name="end">The top of the float, or the mouth of the leaping fish.</param>
    public static LinePose Of(in CastScene scene, Vector2 tip, Vector2 end)
    {
        CastBeat beat = scene.Beat;
        float slack = MathF.Min(SlackMost, SlackBase + (Vector2.Distance(tip, end) * SlackShare));
        return beat.Moment switch
        {
            CastMoment.Throw when beat.Age > CastStory.WindSeconds => new LinePose(end, 6f * (1f - beat.Progress), 0f, Shown: true),
            CastMoment.Wait or CastMoment.Nibble => new LinePose(end, slack, 0f, Shown: true),
            CastMoment.Bite => new LinePose(
                end, slack * (1f - beat.Progress), scene.Still || beat.Progress < 1f ? 0f : MathF.Sin(scene.Time * ShakeRadians) * ShakeUnits, Shown: true),
            CastMoment.Fight => new LinePose(
                end, 0f, scene.Still ? 0f : MathF.Sin(scene.Time * ShakeRadians) * ShakeUnits * (scene.Slipping ? 1.6f : 0.8f), Shown: true),
            CastMoment.Lift => new LinePose(end, 0f, 0f, Shown: true),
            CastMoment.Empty => new LinePose(end, slack * 0.5f * (1f - beat.Progress), 0f, Shown: true),
            CastMoment.CalledOff => new LinePose(end, slack * (1f + beat.Progress) * (1f - beat.Progress), 0f, Shown: true),
            CastMoment.None or CastMoment.Hold or CastMoment.Snap or _ => default,
        };
    }
}
