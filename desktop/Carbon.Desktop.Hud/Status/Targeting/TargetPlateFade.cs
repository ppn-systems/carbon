// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Status.Targeting;

/// <summary>The fade of the target card: 150 ms in and out.</summary>
internal sealed class TargetPlateFade
{
    /// <summary>Length of the fade, either way.</summary>
    public const float Seconds = 0.15f;

    /// <summary>Gets how opaque the card is, 0 to 1.</summary>
    public float Opacity { get; private set; }

    /// <summary>Moves toward shown or hidden.</summary>
    public void Step(float dt, bool shown) =>
        this.Opacity = Math.Clamp(this.Opacity + ((shown ? dt : -dt) / Seconds), 0f, 1f);
}
