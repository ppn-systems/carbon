// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>
/// The flash of a skill cast, a function of the time into the action: where the hand is that it shows at, when it shows and
/// how strong its light is. It shows as the motes finish closing, and never on the body of the caster.
/// </summary>
/// <param name="Age">Seconds since the cast began.</param>
internal readonly record struct CastFlash(float Age)
{
    public const float Seconds = 0.09f;
    public const float LightSeconds = 0.2f;
    public const float LightRadius = 90f;
    public const float LightIntensity = 0.5f;

    // From the middle of the chest along the aim: far enough that nothing 8 units around the hand reaches the body.
    private const float HandFromChest = 20f;
    private const float ChestHeight = 8f;

    /// <summary>Gets whether the flash is painted.</summary>
    public bool IsShown => this.Since >= 0f && this.Since < Seconds;

    /// <summary>Gets the strength of the flash's light.</summary>
    public float Light => this.Since >= 0f && this.Since < LightSeconds ? LightIntensity * (1f - (this.Since / LightSeconds)) : 0f;

    private float Since => this.Age - CastMotesPainter.Seconds;

    /// <summary>Gets where the hand of a caster at <paramref name="origin"/> is as it casts along <paramref name="aim"/>.</summary>
    public static Vector2 Hand(Vector2 origin, Vector2 aim)
    {
        Vector2 unit = aim.LengthSquared() > 1e-4f ? Vector2.Normalize(aim) : Vector2.UnitY;
        return origin + new Vector2(0f, -ChestHeight) + (unit * HandFromChest);
    }
}
