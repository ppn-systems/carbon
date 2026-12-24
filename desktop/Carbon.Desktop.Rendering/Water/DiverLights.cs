// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>
/// The light a diver carries (ADR-032 D13): a cold glow around the local player, fading in as they go under, and a
/// weaker one around other divers in view. Cosmetic only; which players dive is read from the generated terrain.
/// </summary>
internal sealed class DiverLights
{
    /// <summary>Most other divers given a light.</summary>
    internal const int MaxOthers = 8;

    private const float Radius = 180f;
    private const float OwnIntensity = 0.55f;
    private const float OtherIntensity = 0.35f;
    private const float FadeSeconds = 0.4f;
    private static readonly Vector2 s_chest = new(0f, -14f);
    private static readonly ColorRgba s_color = new(191, 239, 255);

    private float _fade;

    /// <summary>Adds this frame's diver lights to <paramref name="lights"/>.</summary>
    /// <param name="lights">The frame's light list.</param>
    /// <param name="water">The local player's water view.</param>
    /// <param name="player">The local player's position.</param>
    /// <param name="others">The remote entities.</param>
    /// <param name="world">The terrain the others' depth is read from.</param>
    /// <param name="view">The visible world rectangle.</param>
    /// <param name="frameDt">Frame time in seconds.</param>
    public void Collect(
        List<PointLight> lights,
        in WaterView water,
        Vector2 player,
        IReadOnlyList<RemoteEntityView> others,
        ChunkWorld2D world,
        in RectangleF view,
        float frameDt)
    {
        ArgumentNullException.ThrowIfNull(lights);
        ArgumentNullException.ThrowIfNull(others);
        ArgumentNullException.ThrowIfNull(world);

        bool diving = water.SwimState == SwimState.Diving;
        _fade = diving ? MathF.Min(1f, _fade + (frameDt / FadeSeconds)) : 0f;
        if (diving)
        {
            lights.Add(new PointLight(player + s_chest, Radius, s_color, OwnIntensity * _fade));
        }

        int added = 0;
        for (int i = 0; i < others.Count && added < MaxOthers; i++)
        {
            RemoteEntityView other = others[i];
            if (other.Kind != EntityKind.Player ||
                (other.MaxHealth > 0f && other.CurrentHealth <= 0f) ||
                !Reaches(in view, other.Position, Radius) ||
                world.GetWaterDepthAt(other.Position) < WaterDepth.DeepFrom)
            {
                continue;
            }

            lights.Add(new PointLight(other.Position + s_chest, Radius, s_color, OtherIntensity));
            added++;
        }
    }

    /// <summary>Returns whether a light of <paramref name="radius"/> at <paramref name="position"/> can be seen.</summary>
    internal static bool Reaches(in RectangleF view, Vector2 position, float radius) =>
        position.X + radius >= view.X && position.X - radius <= view.Right &&
        position.Y + radius >= view.Y && position.Y - radius <= view.Bottom;
}
