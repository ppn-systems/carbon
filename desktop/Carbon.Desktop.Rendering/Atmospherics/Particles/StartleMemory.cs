// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>
/// Small animals that have taken fright: each flees straight away from whoever came too close, stays there while they
/// are near and drifts back once they leave. A handful of slots, reused; nothing allocates.
/// </summary>
internal sealed class StartleMemory
{
    private const float ReturnSeconds = 1.2f;
    private const float ForgetSeconds = 2f;
    private readonly Fright[] _frights = new Fright[16];

    /// <summary>Gets how far animal <paramref name="key"/> stands from where it would be.</summary>
    /// <param name="key">The animal.</param>
    /// <param name="position">Where it would be, undisturbed.</param>
    /// <param name="player">Who may frighten it.</param>
    /// <param name="time">Animation clock in seconds.</param>
    /// <param name="trigger">How close frightens it.</param>
    /// <param name="reach">How far it flees.</param>
    /// <param name="seconds">How long the flight takes.</param>
    /// <returns>The offset to add to the position.</returns>
    public Vector2 Offset(uint key, Vector2 position, Vector2 player, float time, float trigger, float reach, float seconds)
    {
        int slot = -1;
        int free = -1;
        for (int i = 0; i < _frights.Length; i++)
        {
            ref readonly Fright f = ref _frights[i];
            if (f.Active && f.Key == key && time - f.SeenAt <= ForgetSeconds)
            {
                slot = i;
                break;
            }

            if (free < 0 && (!f.Active || time - f.SeenAt > ForgetSeconds || time < f.SeenAt))
            {
                free = i;
            }
        }

        float distance = Vector2.Distance(position, player);
        if (slot < 0)
        {
            if (distance >= trigger || free < 0)
            {
                return Vector2.Zero;
            }

            Vector2 away = distance > 0.001f ? (position - player) / distance : new Vector2(1f, 0f);
            _frights[free] = new Fright(true, key, time, -1f, time, away);
            return Vector2.Zero;
        }

        ref Fright fright = ref _frights[slot];
        float calm = trigger + reach;
        float releasedAt = fright.ReleasedAt;
        if (distance > calm && releasedAt < 0f)
        {
            releasedAt = time;
        }
        else if (distance <= calm)
        {
            releasedAt = -1f;
        }

        fright = fright with { ReleasedAt = releasedAt, SeenAt = time };
        float gone = Math.Clamp((time - fright.StartedAt) / seconds, 0f, 1f);
        gone = 1f - ((1f - gone) * (1f - gone));
        if (releasedAt >= 0f)
        {
            float back = (time - releasedAt) / ReturnSeconds;
            if (back >= 1f)
            {
                fright = default;
                return Vector2.Zero;
            }

            gone *= 1f - (back * back * (3f - (2f * back)));
        }

        return fright.Away * (reach * gone);
    }

    private readonly record struct Fright(bool Active, uint Key, float StartedAt, float ReleasedAt, float SeenAt, Vector2 Away);
}
