// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.VectorArt.Characters.Face;

/// <summary>
/// The face of a modular character: a pure function of what it plays, whether it was just hit, the clock and who it is. It blinks
/// every 2.4 to 5.5 seconds (the blink stays with reduced motion), squints for as long as the hit lasts, keeps its eyes shut when down or
/// asleep and chews while eating.
/// </summary>
/// <param name="Eyes">The eyes.</param>
/// <param name="Mouth">The mouth.</param>
internal readonly record struct FaceExpression(EyeState Eyes, MouthState Mouth)
{
    /// <summary>Seconds of one bite of the eating rhythm.</summary>
    internal const float BiteSeconds = 0.56f;

    /// <summary>Seconds the lids are half shut on each side of a blink.</summary>
    internal const float HalfSeconds = 0.03f;

    /// <summary>Seconds the eyes stay shut in a blink.</summary>
    internal const float ClosedSeconds = 0.06f;

    // Blinks sit one per slot, moved inside it by at most Jitter, so two of them are 2.4 to 5.5 seconds apart.
    internal const float SlotSeconds = 3.95f;
    internal const float Jitter = 0.775f;

    internal static FaceExpression Of(string clip, float hitRemaining, float time, int actorSeed)
    {
        if (string.Equals(clip, "downed", StringComparison.Ordinal) || string.Equals(clip, "sleep", StringComparison.Ordinal)
            || string.Equals(clip, "abed", StringComparison.Ordinal))
        {
            return new FaceExpression(EyeState.Closed, MouthState.Rest);
        }

        // The whole hit window, which the session counts down from the hit.
        if (hitRemaining > 0f)
        {
            return new FaceExpression(EyeState.Squint, MouthState.Hurt);
        }

        MouthState mouth = string.Equals(clip, "eat", StringComparison.Ordinal)
            ? (time % BiteSeconds < BiteSeconds * 0.5f ? MouthState.ChewOpen : MouthState.ChewShut)
            : MouthState.Rest;
        return new FaceExpression(Blink(time, actorSeed), mouth);
    }

    /// <summary>Gets when the blink of slot <paramref name="slot"/> starts for this actor.</summary>
    internal static float BlinkStart(int slot, int actorSeed)
    {
        uint hash = unchecked((uint)((slot * 374761393) + (actorSeed * 668265263)));
        hash = (hash ^ (hash >> 13)) * 1274126177u;
        float unit = ((hash ^ (hash >> 16)) & 0xFFFF) / 65535f;
        return (slot * SlotSeconds) + (SlotSeconds * 0.5f) + (((unit * 2f) - 1f) * Jitter);
    }

    // A still picture (no clock) always has its eyes open.
    private static EyeState Blink(float time, int actorSeed)
    {
        if (time <= 0f)
        {
            return EyeState.Open;
        }

        float since = time - BlinkStart((int)(time / SlotSeconds), actorSeed);
        if (since < 0f || since >= (2f * HalfSeconds) + ClosedSeconds)
        {
            return EyeState.Open;
        }

        return since >= HalfSeconds && since < HalfSeconds + ClosedSeconds ? EyeState.Closed : EyeState.Half;
    }
}
