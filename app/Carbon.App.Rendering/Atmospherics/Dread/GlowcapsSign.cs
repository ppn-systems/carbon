// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Common.LightingAndWeather;

namespace Carbon.App.Rendering.Atmospherics.Dread;

/// <summary>
/// The glows along a way go out one after another, as if something walked past, and come back together. It only takes
/// light from what the frame has collected; the carried light is collected later and is never touched.
/// </summary>
internal static class GlowcapsSign
{
    private const float WalkSeconds = 3f;
    private const float HalfWidth = 3f;
    private const float Left = 0.08f;

    /// <summary>Dims the lights near the way walked so far.</summary>
    public static void Dim(List<PointLight> lights, in Sign sign, float tileSize)
    {
        float walked = Math.Clamp(sign.Age / WalkSeconds, 0f, 1f) * 10f * tileSize;
        float back = Math.Clamp((sign.Seconds - sign.Age) / (sign.Seconds - WalkSeconds), 0f, 1f);
        float reach = HalfWidth * tileSize;
        Span<PointLight> all = CollectionsMarshal.AsSpan(lights);
        for (int i = 0; i < all.Length; i++)
        {
            Vector2 from = all[i].Position - sign.Place;
            float along = Vector2.Dot(from, sign.Toward);
            if (along < 0f || along > walked || Vector2.DistanceSquared(from, sign.Toward * along) > reach * reach)
            {
                continue;
            }

            all[i] = all[i] with { Intensity = all[i].Intensity * float.Lerp(1f, Left, back) };
        }
    }
}
