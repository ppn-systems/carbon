// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Effects;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>The light a shot of an element gives the ground; a plain one gives none.</summary>
internal static class ShotGlow
{
    /// <summary>Gets the light of <paramref name="kind"/> at <paramref name="at"/>, if the settings allow one.</summary>
    public static bool TryOf(ShotKind kind, Vector2 at, in ShotSettings settings, out PointLight light)
    {
        ArgumentNullException.ThrowIfNull(kind);
        light = default;
        if (kind.Element == Element.Plain || !EffectLights.Allowed(settings.Low, settings.ReduceFlashes))
        {
            return false;
        }

        bool heavy = kind.Size == ShotSize.Heavy;
        float radius = heavy ? 62f : kind.Form == ShotForm.Orb ? 46f : 34f;
        light = new PointLight(at, radius, ElementInks.Of(kind.Element).Middle, heavy ? 0.55f : 0.45f);
        return true;
    }
}
