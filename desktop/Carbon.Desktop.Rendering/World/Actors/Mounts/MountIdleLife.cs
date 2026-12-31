// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>
/// What a standing animal does: an ear flicks, the tail swings, the eyes blink and after a while it rests. A pure
/// function of who it is, the clock and how long it has stood, so nothing is stored.
/// </summary>
/// <param name="Ear">How far an ear is flicked, 0 to 1.</param>
/// <param name="Tail">The tail swing in radians.</param>
/// <param name="Blinks">Whether the eyes are shut.</param>
/// <param name="Rest">How far it has gone over to its rest (grazing, panting), 0 to 1.</param>
internal readonly record struct MountIdleLife(float Ear, float Tail, bool Blinks, float Rest)
{
    /// <summary>Seconds of standing after which it rests.</summary>
    public const float RestAfterSeconds = 6f;

    private const float RestBlendSeconds = 0.5f;
    private const float EarSeconds = 0.16f;
    private const float TailSeconds = 0.5f;
    private const float BlinkSeconds = 0.12f;
    private const float TailSwing = 25f * MathF.PI / 180f;

    /// <summary>Gets the life of animal <paramref name="id"/> at <paramref name="clock"/>.</summary>
    /// <param name="id">The rider's network id.</param>
    /// <param name="clock">Render clock in seconds.</param>
    /// <param name="standing">Seconds since it stopped.</param>
    public static MountIdleLife Of(ulong id, float clock, float standing)
    {
        float ear = Moment(id, clock, 5.5f, 1.5f, EarSeconds, 1U);
        float tail = Moment(id, clock, 7f, 2f, TailSeconds, 2U);
        float blink = Moment(id, clock, 3.7f, 1.5f, BlinkSeconds, 3U);
        return new MountIdleLife(
            ear < 0f ? 0f : MathF.Sin(MathF.PI * ear),
            tail < 0f ? 0f : MathF.Sin(MathF.Tau * tail) * TailSwing,
            blink >= 0f,
            Math.Clamp((standing - RestAfterSeconds) / RestBlendSeconds, 0f, 1f));
    }

    // Once every period, give or take the jitter; returns the progress 0..1 while it lasts, else -1.
    private static float Moment(ulong id, float clock, float period, float jitter, float seconds, uint salt)
    {
        float shifted = clock + (Hash(id, salt, 0U) * period);
        float slot = MathF.Floor(shifted / period);
        float start = Hash(id, salt, (uint)slot + 1U) * jitter;
        float into = shifted - (slot * period) - start;
        return into >= 0f && into < seconds ? into / seconds : -1f;
    }

    private static float Hash(ulong id, uint salt, uint slot)
    {
        ulong h = (id * 0x9E3779B97F4A7C15UL) ^ (salt * 0xBF58476D1CE4E5B9UL) ^ (slot * 0x94D049BB133111EBUL);
        h ^= h >> 29;
        h *= 0xBF58476D1CE4E5B9UL;
        h ^= h >> 32;
        return (h & 0xFFFF) / 65536f;
    }
}
