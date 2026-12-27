// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// The last hit of one figure (ADR-179 D8). The white of a hit is over after <see cref="HurtWindow.Seconds"/>, the give of
/// the body is not, so the hit has a clock of its own, started when the window is seen to open.
/// </summary>
internal struct HitReaction
{
    /// <summary>A blow under this share of the health is a graze.</summary>
    public const float GrazeShare = 0.05f;

    /// <summary>How strong a graze is.</summary>
    public const float GrazeStrength = 0.5f;

    private float _left;
    private float _at;
    private bool _struck;
    private bool _behind;
    private Vector2 _away;
    private float _strength;

    /// <summary>Gets how the last hit is answered now.</summary>
    /// <param name="left">Seconds left of the hit window; it opens anew with each hit.</param>
    /// <param name="away">The way from the attacker to the figure, or zero for a blow from where it faces.</param>
    /// <param name="facing">Where the figure faces.</param>
    /// <param name="share">The share of its health the blow took, or 0 where that is not told.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    public Struck Step(float left, Vector2 away, Vector2 facing, float share, float animTime)
    {
        if (left > _left + 1e-3f)
        {
            Vector2 ahead = facing.LengthSquared() > 1e-4f ? Vector2.Normalize(facing) : Vector2.UnitY;
            _struck = true;
            _at = animTime - (HurtWindow.Seconds - left);
            _away = away.LengthSquared() > 1e-4f ? Vector2.Normalize(away) : -ahead;
            _behind = Vector2.Dot(_away, ahead) > 0.25f;
            _strength = share > 0f && share < GrazeShare ? GrazeStrength : 1f;
        }

        _left = left;
        return _struck ? new Struck(animTime - _at, _behind, _away, _strength) : new Struck(-1f, false, default, 1f);
    }
}
