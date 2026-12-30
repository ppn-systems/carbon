// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;
using Carbon.Desktop.VectorArt.Animation.Poses;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// Chooses the gestures of a build for what happens to a figure: its hit, its mood and, for a pet, its gladness
/// (ADR-179 D6, D8, D10, D11). Pure.
/// </summary>
internal static class Reactions
{
    private const float GladSeconds = PetPosture.GladSeconds;

    /// <summary>Puts the gestures and the shove on <paramref name="frame"/>.</summary>
    /// <param name="frame">The figure without them.</param>
    /// <param name="moment">What it is about.</param>
    /// <param name="feeling">What it feels.</param>
    /// <param name="struck">How it answers its last hit.</param>
    public static FigureFrame Onto(in FigureFrame frame, in FigureMoment moment, in Feeling feeling, in Struck struck)
    {
        if (moment.Rig.Build is not { Gestures: { } gestures })
        {
            return frame;
        }

        bool still = moment.Feel.ReduceMotion;
        PoseGesture hurt = default;
        Vector2 shove = default;
        Vector2? squash = null;
        if (!moment.Down && struck.Age >= 0f)
        {
            float amplitude = moment.HurtAmplitude * struck.Strength;
            float weight = MonsterHurtPose.Weight(struck.Age) * amplitude;
            hurt = new PoseGesture(struck.FromBehind ? gestures.HurtBack : gestures.HurtFront, 0f, weight);
            if (moment.Shoves && !still && weight > 0f)
            {
                (float distance, Vector2 scale) = MonsterHurtPose.Sample(struck.Age, amplitude);
                (shove, squash) = (struck.Away * distance, scale);
            }
        }

        return frame with
        {
            Layers = frame.Layers with
            {
                Hurt = hurt,
                Bearing = BearingOf(gestures, in moment, in feeling, in frame),
                Mood = MoodOf(gestures, in moment, in feeling),
            },
            Shove = shove,
            Squash = squash,
        };
    }

    // A weary one holds its head low and dips deeper at each step; one that gave up keeps its head down.
    private static PoseGesture BearingOf(BodyGestures gestures, in FigureMoment moment, in Feeling feeling, in FigureFrame frame)
    {
        if (feeling.Weary > 0f)
        {
            bool walks = !frame.Normalized && ActorGait.IsDrawnWalking(moment.Velocity)
                && moment.Rig.TryGetAnimation(frame.Clip, out CompiledVectorAnimation? _);
            float phase = 0f;
            if (!moment.Feel.ReduceMotion && moment.Rig.TryGetAnimation(frame.Clip, out CompiledVectorAnimation? clip))
            {
                phase = walks ? frame.Time / clip.Duration : frame.Time / gestures.Weary.Duration;
                phase -= System.MathF.Floor(phase);
            }

            return new PoseGesture(gestures.Weary, phase, feeling.Weary);
        }

        return feeling.Low > 0f && !moment.Feel.ReduceMotion ? new PoseGesture(gestures.GiveUp, 1f, feeling.Low) : default;
    }

    private static PoseGesture MoodOf(BodyGestures gestures, in FigureMoment moment, in Feeling feeling)
    {
        if (moment.Feel.ReduceMotion || moment.Down)
        {
            return default;
        }

        if (moment.Posture.Act == PetAct.Glad)
        {
            return new PoseGesture(gestures.Glad, System.Math.Clamp(moment.Posture.Seconds / GladSeconds, 0f, 1f));
        }

        return feeling.Notice >= 0f ? new PoseGesture(gestures.Notice, feeling.Notice)
            : feeling.GiveUp >= 0f ? new PoseGesture(gestures.GiveUp, feeling.GiveUp)
            : default;
    }
}
