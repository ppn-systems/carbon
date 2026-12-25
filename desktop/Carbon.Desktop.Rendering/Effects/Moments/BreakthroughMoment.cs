// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Effects.Moments;

/// <summary>
/// One instant of a breakthrough at a player's feet, a function of its age and the player's settings alone: cells are
/// drawn in to the feet, a ring of cells opens to <see cref="RingTiles"/>, motes rise, and a light dies away.
/// </summary>
/// <param name="Age">Seconds since the realm rose.</param>
/// <param name="ReduceMotion">No draw-in and no ring.</param>
/// <param name="ReduceFlashes">No light, and the ring and the draw-in at half strength.</param>
/// <param name="Low">No motes and no light.</param>
internal readonly record struct BreakthroughMoment(float Age, bool ReduceMotion, bool ReduceFlashes, bool Low)
{
    public const float Seconds = 1.6f;
    public const float GatherSeconds = 0.25f;
    public const float RingGoneAt = 0.7f;
    public const float LightGoneAt = 1.2f;
    public const float GlowGoneAt = 1f;
    public const float RingTiles = 2.5f;
    public const float LightRadius = 220f;
    public const float LightIntensity = 0.7f;

    private const float RingStartTiles = 0.55f;
    private const float GlowStartTiles = 0.7f;
    private const float GlowFullTiles = 1.35f;

    /// <summary>Gets how far the drawn cells are on their way to the feet, 0 to 1, or -1 when none are drawn.</summary>
    public float Gather => !this.ReduceMotion && this.Age >= 0f && this.Age < GatherSeconds ? this.Age / GatherSeconds : -1f;

    /// <summary>Gets the ring's radius in tiles, or 0 when there is no ring.</summary>
    public float RingRadius
    {
        get
        {
            if (this.ReduceMotion || this.Age < GatherSeconds || this.Age >= RingGoneAt)
            {
                return 0f;
            }

            float t = (this.Age - GatherSeconds) / (RingGoneAt - GatherSeconds);
            float left = 1f - t;
            return float.Lerp(RingStartTiles, RingTiles, 1f - (left * left * left));
        }
    }

    /// <summary>Gets how opaque the ring is, 0 to 1.</summary>
    public float RingOpacity
    {
        get
        {
            if (this.RingRadius <= 0f)
            {
                return 0f;
            }

            float t = (this.Age - GatherSeconds) / (RingGoneAt - GatherSeconds);
            return (1f - (t * t)) * this.FlashShare;
        }
    }

    /// <summary>Gets how strong the pool of colour on the ground is, 0 to 1. It only fades, so it stays with reduced motion.</summary>
    public float Glow => this.Age < GatherSeconds || this.Age >= GlowGoneAt
        ? 0f
        : (1f - ((this.Age - GatherSeconds) / (GlowGoneAt - GatherSeconds))) * this.FlashShare;

    /// <summary>Gets the radius of the pool in tiles: it spreads at first, and with reduced motion is at its size at once.</summary>
    public float GlowTiles => this.ReduceMotion
        ? GlowFullTiles
        : float.Lerp(GlowStartTiles, GlowFullTiles, Math.Clamp((this.Age - GatherSeconds) * 4f, 0f, 1f));

    /// <summary>Gets how strong the drawn cells are, 0 to 1.</summary>
    public float FlashShare => this.ReduceFlashes ? 0.5f : 1f;

    /// <summary>Gets whether motes rise at this age.</summary>
    public bool HasMotes => !this.Low && this.Age >= GatherSeconds && this.Age < Seconds;

    /// <summary>Gets the light's strength; 0 with reduced flashes or on Low.</summary>
    public float Light => !EffectLights.Allowed(this.Low, this.ReduceFlashes) || this.Age < 0f || this.Age >= LightGoneAt
        ? 0f
        : LightIntensity * (1f - (this.Age / LightGoneAt));
}
