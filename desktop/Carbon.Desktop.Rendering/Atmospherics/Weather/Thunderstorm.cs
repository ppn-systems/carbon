// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;

namespace Carbon.Desktop.Rendering.Atmospherics.Weather;

/// <summary>When a thunderstorm flashes and how the flash dies.</summary>
internal sealed class Thunderstorm
{
    private float _nextAt = 5f;

    /// <summary>Gets the brightness of the flash as it strikes, 0..1.</summary>
    public float Flash { get; private set; }

    /// <summary>Advances the flash, and strikes again when its time has come.</summary>
    /// <param name="dt">Frame time in seconds.</param>
    /// <param name="time">The animation clock.</param>
    /// <param name="raging">Whether a thunderstorm is overhead.</param>
    public void Step(float dt, float time, bool raging)
    {
        if (dt <= 0f)
        {
            return;
        }

        if (this.Flash > 0f)
        {
            this.Flash = MathF.Max(0f, this.Flash - (dt * 4.2f));
        }

        if (!raging)
        {
            this.Flash = 0f;
            return;
        }

        if (time >= _nextAt)
        {
            this.Flash = 0.85f;
            int salt = (int)(time * 10f);
            _nextAt = time + 4.2f + (AmbientAnimator.Hash01(97u, salt) * 4.8f);
        }
    }

    /// <summary>Puts the flash out; the time of the next one stands.</summary>
    public void Quench() => this.Flash = 0f;

    /// <summary>Gets the flash as the player is shown it: softened under <c>reduce_flashes</c>, as the hit flashes are.</summary>
    public float ShownFlash(in ImpactFeelOptions feel) => feel.ScaleFlash(this.Flash);

    /// <summary>Gets the opacity of the rectangle the flash lays over the view (0..140).</summary>
    public byte OverlayAlpha(in ImpactFeelOptions feel) => (byte)Math.Clamp(MathF.Round(this.ShownFlash(in feel) * 115f), 0f, 140f);
}
