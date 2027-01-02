// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Common;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World.Actors.Badges;

/// <summary>
/// How the fire of the keeper of the Root Fire dies with it (ADR-227 D10): it falls still burning, the chest first, the
/// rest goes out as it lands, and one ember is left on the ground until that is dark too.
/// </summary>
internal static class KeeperFall
{
    /// <summary>How long the last ember glows after the body lands, in seconds.</summary>
    public const float EmberSeconds = 0.9f;

    // Where the ember lies from the feet, as shares of the drawn height: beside the chest of the fallen body.
    private const float EmberAside = 0.08f;
    private const float EmberUp = 0.07f;

    private static readonly ColorRgba s_glow = new(234, 88, 12, 90);
    private static readonly ColorRgba s_ember = new(255, 190, 80, 255);

    /// <summary>Gets what the keeper wears while it dies: it burns until it lies, where its dead look takes over and no flame of its rage is left.</summary>
    public static RigOverlay Look(RigOverlay overlays, bool landed) =>
        landed ? (overlays & ~RigOverlay.Rage) | RigOverlay.Fallen : overlays & ~RigOverlay.Fallen;

    /// <summary>Draws the last ember.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="foot">Where the keeper stood.</param>
    /// <param name="height">How high it was drawn.</param>
    /// <param name="sinceLanding">Seconds since the body landed.</param>
    public static void DrawEmber(GeometryBatch batch, Vector2 foot, float height, float sinceLanding)
    {
        if (sinceLanding is < 0f or >= EmberSeconds)
        {
            return;
        }

        // It flares twice, each time weaker, and is gone.
        float left = 1f - (sinceLanding / EmberSeconds);
        float strength = left * (0.65f + (0.35f * MathF.Abs(MathF.Cos(sinceLanding * 9f))));
        float px = PixelGround.Pixel(batch);
        Vector2 at = foot + new Vector2(height * EmberAside, -height * EmberUp);
        PixelGround.Disk(batch, at, px * 4f, px * 3f, s_glow.WithAlpha((byte)(s_glow.A * strength)));
        PixelGround.Disk(batch, at, px * 1.5f, px * 1.5f, s_ember.WithAlpha((byte)(s_ember.A * strength)));
    }
}
