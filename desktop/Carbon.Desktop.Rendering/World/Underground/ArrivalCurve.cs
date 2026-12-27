// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>
/// The first second of a place under the ground, as a pure function of its age: the dark begins three times as bright as it
/// ends and settles, never darker than after, and the torches of an arena catch one after another.
/// </summary>
internal static class ArrivalCurve
{
    /// <summary>How long the dark takes to settle, in seconds.</summary>
    public const float Settle = 1.2f;

    /// <summary>The one fade of Reduce Flashes, in seconds.</summary>
    public const float CalmFade = 0.6f;

    private const float FirstCatch = 0.15f;
    private const float LastCatch = 0.9f;
    private const float Catching = 0.1f;
    private const float Opening = 3f;

    /// <summary>Gets how many times as bright as its settled dark the place is at this age; 1 and no less.</summary>
    public static float Brightness(float age, bool reduceFlashes)
    {
        float left = 1f - Math.Clamp(age / (reduceFlashes ? CalmFade : Settle), 0f, 1f);
        return 1f + ((Opening - 1f) * left * left);
    }

    /// <summary>Gets how much of torch <paramref name="index"/> of <paramref name="count"/> burns at this age, 0..1.</summary>
    public static float TorchShare(int index, int count, float age, bool reduceMotion, bool reduceFlashes)
    {
        if (reduceMotion)
        {
            return 1f;
        }

        if (reduceFlashes)
        {
            return Math.Clamp(age / CalmFade, 0f, 1f);
        }

        float caught = FirstCatch + ((LastCatch - FirstCatch) * index / Math.Max(1, count - 1));
        return Math.Clamp((age - caught) / Catching, 0f, 1f);
    }
}
