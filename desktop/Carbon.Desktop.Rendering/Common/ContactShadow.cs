// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Common;

/// <summary>The shadow under what stands on the ground: the contact ellipse, and the sun shadow of what is no tree and no actor.</summary>
internal static class ContactShadow
{
    private const float ContactWidth = 1.15f;
    private const float ContactInnerAlpha = 110f;
    private const float ContactOuterAlpha = 55f;

    /// <summary>Peak alpha of the sun shadow of a prop that is not a tree.</summary>
    private const float PropShadowDarkness = 55f;

    private static readonly ColorRgba s_contact = new(10, 14, 23);

    /// <summary>The contact shadow alone, for anything that stands on the ground.</summary>
    public static void Draw(GeometryBatch batch, Vector2 footPos, float radius, float scale = 1f, float strength = 1f)
    {
        float rx = radius * ContactWidth * scale;
        PixelGround.SteppedDisk(
            batch,
            footPos + new Vector2(0f, 1f),
            rx,
            rx * PixelGround.Flatten,
            s_contact.WithAlpha((byte)MathF.Round(ContactInnerAlpha * strength)),
            s_contact.WithAlpha((byte)MathF.Round(ContactOuterAlpha * strength)));
    }

    /// <summary>The contact and sun shadow of something standing that is no tree and no actor.</summary>
    public static void DrawProp(GeometryBatch batch, in SunShadow.State sun, Vector2 foot, float radius)
    {
        SunShadow.Draw(batch, in sun, foot, radius * 0.8f, radius * 1.6f, PropShadowDarkness);
        Draw(batch, foot, radius);
    }
}
