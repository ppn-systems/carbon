// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.PostProcessing;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.App.Rendering.Atmospherics;

/// <summary>
/// The quads of the lights: one falloff quad per light, stronger the darker it is. A coreless light takes the plain ring,
/// so that it does not veil the figure that carries it.
/// </summary>
internal static class LampQuads
{
    // The share of a light's brightness its one quad is drawn with: straight onto the scene (Low), and of a coreless one.
    private const float DirectShare = 0.45f;
    private const float RingShare = 0.25f;

    private const float Faintest = 0.02f;

    /// <summary>
    /// The share of a light's brightness its one quad is drawn with in the light map; the lamp's falloff is divided by it,
    /// so that the middle of a light adds up to one.
    /// </summary>
    internal const float LampShare = LightMapRange.LampPeak / LightMapRange.OfAQuad;

    /// <summary>
    /// The side of one falloff in the glow texture, which holds the lamp's on the left and the plain ring's on the right:
    /// one texture, so that the whole pass is one draw however the two kinds of light follow each other.
    /// </summary>
    public const int GlowSize = 64;

    /// <summary>The Low-preset light pass: additive over the darkened scene.</summary>
    public static void Draw(SpriteBatch batch, ITexture glows, List<PointLight> lights, float gloom)
    {
        float strength = MathF.Pow(gloom, 1.3f);
        if (strength >= Faintest)
        {
            DrawGlows(batch, glows, lights, strength, DirectShare, map: false);
        }
    }

    /// <summary>Returns whether any of the lights contributes to the light map this frame.</summary>
    public static bool ReachLightMap(List<PointLight> lights, float gloom)
    {
        float strength = MathF.Pow(gloom, 1.1f);
        if (strength < Faintest)
        {
            return false;
        }

        Span<PointLight> span = CollectionsMarshal.AsSpan(lights);
        for (int i = 0; i < span.Length; i++)
        {
            if (span[i].Intensity * strength >= Faintest)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The light-map pass (ADR-041): lights added into a black map, which the composite adds to the ambient and multiplies
    /// over the scene. One lamp at full strength lights the scene up to <see cref="LightMapRange.LampPeak"/>.
    /// </summary>
    public static void DrawLightMap(SpriteBatch batch, ITexture glows, List<PointLight> lights, float gloom)
    {
        float strength = MathF.Pow(gloom, 1.1f);
        if (strength >= Faintest)
        {
            DrawGlows(batch, glows, lights, strength, LampShare, map: true);
        }
    }

    /// <summary>Gets the opacity of the quad of a light, and whether it is drawn with the plain ring.</summary>
    public static (byte Alpha, bool Ring) QuadOf(in PointLight light, float strength, float share)
    {
        float k = light.Intensity * strength;
        float of = light.Coreless ? RingShare : share;
        return k < Faintest ? ((byte)0, light.Coreless) : ((byte)Math.Clamp(255f * of * k, 0f, 255f), light.Coreless);
    }

    /// <summary>
    /// Gets the colour of a quad in the light map, which holds <see cref="LightMapRange.Held"/> at a full channel. The
    /// colour carries the scale and not the opacity, which has fewer steps to spare.
    /// </summary>
    internal static ColorRgba MapColor(ColorRgba color)
    {
        const float scale = LightMapRange.OfAQuad / LightMapRange.Held;
        return new ColorRgba((byte)(color.R * scale), (byte)(color.G * scale), (byte)(color.B * scale));
    }

    private static void DrawGlows(SpriteBatch batch, ITexture glows, List<PointLight> lights, float strength, float share, bool map)
    {
        Span<PointLight> span = CollectionsMarshal.AsSpan(lights);
        for (int i = 0; i < span.Length; i++)
        {
            ref readonly PointLight light = ref span[i];
            (byte alpha, bool coreless) = QuadOf(in light, strength, share);
            if (alpha == 0)
            {
                continue;
            }

            ColorRgba color = map ? MapColor(light.Color) : light.Color;
            batch.Draw(
                glows,
                light.Position - new Vector2(light.Radius),
                new RectangleF(coreless ? GlowSize : 0f, 0f, GlowSize, GlowSize),
                new ColorRgba(color.R, color.G, color.B, alpha),
                0f,
                Vector2.Zero,
                new Vector2(light.Radius * 2f / GlowSize));
        }
    }
}
