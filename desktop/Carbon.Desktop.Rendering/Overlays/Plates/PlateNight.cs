// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>Whether the night hides a monster's plate (ADR-068).</summary>
internal static class PlateNight
{
    private const float DayRadius = 380f;
    private const float DarkRadius = 135f;

    /// <summary>
    /// Gets whether the plate of <paramref name="actor"/> may show: a passive monster is named only within a radius that
    /// shrinks with the dark, unless a fire or a spell lights it. A light that names nothing does not.
    /// </summary>
    public static bool Shows(in RemoteEntityView actor, float distanceSq, float darkness, ReadOnlySpan<PointLight> lights)
    {
        if (actor.Kind != EntityKind.Monster || darkness <= 0.05f || PlateRule.IsHurt(in actor) || actor.AttackAnimRemaining > 0f)
        {
            return true;
        }

        float radius = DayRadius + ((DarkRadius - DayRadius) * Math.Clamp(darkness, 0f, 1f));
        if (distanceSq <= radius * radius)
        {
            return true;
        }

        for (int i = 0; i < lights.Length; i++)
        {
            ref readonly PointLight light = ref lights[i];
            float lit = light.Radius * 0.9f;
            if (!light.Unnaming && light.Intensity > 0.05f && light.Radius > 1f && Vector2.DistanceSquared(actor.Position, light.Position) <= lit * lit)
            {
                return true;
            }
        }

        return false;
    }
}
