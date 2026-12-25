// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// When the death screen starts to listen: a moment after it has come, so that a press meant for the fight answers
/// nothing. Its buttons look asleep until then.
/// </summary>
internal sealed class DeathScreenWake
{
    public const float Seconds = 0.5f;

    private float _shown;
    private bool _up;

    /// <summary>Gets whether a press that begins now counts.</summary>
    public bool IsAwake => _up && _shown >= Seconds;

    /// <summary>Advances while <paramref name="dead"/>; the frame that brings the screen counts for nothing.</summary>
    public void Step(float frameDt, bool dead)
    {
        _shown = dead && _up ? _shown + MathF.Max(0f, frameDt) : 0f;
        _up = dead;
    }
}
