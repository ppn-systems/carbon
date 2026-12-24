// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// What a landed lightning strike does to the view (docs/art/graphics-quality.md): a short rise of the ambient light,
/// weaker with distance and no more often than <see cref="MinGapSeconds"/>, and camera trauma when it is close.
/// Cosmetic only; allocation-free.
/// </summary>
internal struct LightningImpulse
{
    public const float BoostSeconds = 0.12f;
    public const float MaxBoost = 0.35f;
    public const float LightRangeTiles = 40f;
    public const float ShakeRangeTiles = 12f;
    public const float MaxTrauma = 0.35f;
    public const float MinGapSeconds = 1.5f;

    private float _remaining;
    private float _sinceBoost;
    private float _strength;
    private uint _seen;
    private bool _primed;

    /// <summary>Gets how much the ambient light is raised now (0..<see cref="MaxBoost"/>).</summary>
    public readonly float Boost => _remaining > 0f ? _strength : 0f;

    /// <summary>Advances by one frame and takes in the strikes that have landed.</summary>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="landed">How many strikes have landed so far.</param>
    /// <param name="strike">Where the latest landed.</param>
    /// <param name="listener">The local player.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="reducedFlashes">Turns the brightening off.</param>
    /// <returns>The camera trauma to add this frame.</returns>
    public float Step(float dt, uint landed, Vector2 strike, Vector2 listener, float tileSize, bool reducedFlashes)
    {
        _remaining = MathF.Max(0f, _remaining - dt);
        _sinceBoost += dt;
        if (!_primed)
        {
            // Strikes from before this view was open are old news.
            _primed = true;
            _seen = landed;
            _sinceBoost = MinGapSeconds;
            return 0f;
        }

        if (landed == _seen)
        {
            return 0f;
        }

        _seen = landed;
        float tiles = tileSize > 0f ? Vector2.Distance(strike, listener) / tileSize : float.MaxValue;
        if (!reducedFlashes && tiles < LightRangeTiles && _sinceBoost >= MinGapSeconds)
        {
            _strength = MaxBoost * (1f - (tiles / LightRangeTiles));
            _remaining = BoostSeconds;
            _sinceBoost = 0f;
        }

        return tiles < ShakeRangeTiles ? MaxTrauma * (1f - (tiles / ShakeRangeTiles)) : 0f;
    }
}
