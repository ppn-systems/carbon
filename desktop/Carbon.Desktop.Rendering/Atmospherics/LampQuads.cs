// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Rendering.Atmospherics;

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

    /// <summary>The Low-preset light pass: additive over the darkened scene.</summary>
    public static void Draw(SpriteBatch batch, ITexture lamp, ITexture ring, List<PointLight> lights, float gloom)
    {
        float strength = MathF.Pow(gloom, 1.3f);
        if (strength >= Faintest)
        {
            DrawGlows(batch, lamp, ring, lights, strength, DirectShare);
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
    /// The light-map pass (ADR-041): lights added into a map cleared to the ambient, which the composite multiplies over
    /// the scene. The map stores half the light, so these peaks (0.7 × intensity) light the scene up to about 1.4×.
    /// </summary>
    public static void DrawLightMap(SpriteBatch batch, ITexture lamp, ITexture ring, List<PointLight> lights, float gloom)
    {
        float strength = MathF.Pow(gloom, 1.1f);
        if (strength >= Faintest)
        {
            DrawGlows(batch, lamp, ring, lights, strength, WorldLightingPass.LampShare);
        }
    }

    /// <summary>Gets the opacity of the quad of a light, and whether it is drawn with the plain ring.</summary>
    public static (byte Alpha, bool Ring) QuadOf(in PointLight light, float strength, float share)
    {
        float k = light.Intensity * strength;
        float of = light.Coreless ? RingShare : share;
        return k < Faintest ? ((byte)0, light.Coreless) : ((byte)Math.Clamp(255f * of * k, 0f, 255f), light.Coreless);
    }

    private static void DrawGlows(SpriteBatch batch, ITexture lamp, ITexture ring, List<PointLight> lights, float strength, float share)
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

            RectangleF rect = new(light.Position.X - light.Radius, light.Position.Y - light.Radius, light.Radius * 2f, light.Radius * 2f);
            batch.Draw(coreless ? ring : lamp, in rect, new ColorRgba(light.Color.R, light.Color.G, light.Color.B, alpha));
        }
    }
}
