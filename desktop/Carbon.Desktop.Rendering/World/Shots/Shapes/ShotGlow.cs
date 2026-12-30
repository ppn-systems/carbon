// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Shots.Shapes;

/// <summary>
/// The light a shot gives the ground: its element's colour, and a faint warm one for a hostile plain shot, which must be
/// dodged by night. A friendly plain arrow gives none.
/// </summary>
internal static class ShotGlow
{
    private static readonly ColorRgba s_warm = new(255, 226, 180);

    /// <summary>Gets the light of <paramref name="kind"/> at <paramref name="at"/>, if the settings allow one.</summary>
    public static bool TryOf(ShotKind kind, bool hostile, Vector2 at, in ShotSettings settings, out PointLight light)
    {
        ArgumentNullException.ThrowIfNull(kind);
        light = default;
        bool plain = kind.Element == Element.Plain;
        if ((plain && !hostile) || !EffectLights.Allowed(settings.Low, settings.ReduceFlashes))
        {
            return false;
        }

        if (plain)
        {
            light = new PointLight(at, 32f, s_warm, 0.45f);
            return true;
        }

        bool heavy = kind.Size == ShotSize.Heavy;
        float radius = heavy ? 62f : kind.Form == ShotForm.Orb ? 46f : 34f;
        light = new PointLight(at, radius, ElementInks.Of(kind.Element).Middle, heavy ? 0.55f : 0.45f);
        return true;
    }
}
