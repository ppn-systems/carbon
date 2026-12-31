// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Actors.Badges;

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
    /// <param name="world">The other entities, their held items and the terrain their depth is read from.</param>
    /// <param name="view">The visible world rectangle.</param>
    /// <param name="frameDt">Frame time in seconds.</param>
    /// <param name="lit">Whether it is dark enough for lamps to show; the fade runs either way.</param>
    /// <param name="coreless">Whether the own light is drawn without its bright middle (Low quality).</param>
    public void Collect(
        List<PointLight> lights,
        in WaterView water,
        Vector2 player,
        IWorldReadModel world,
        in RectangleF view,
        float frameDt,
        bool lit,
        bool coreless = false)
    {
        ArgumentNullException.ThrowIfNull(lights);
        ArgumentNullException.ThrowIfNull(world);

        bool diving = water.SwimState == SwimState.Diving;
        _fade = diving ? MathF.Min(1f, _fade + (frameDt / FadeSeconds)) : 0f;
        if (!lit)
        {
            return;
        }

        if (diving)
        {
            lights.Add(new PointLight(player + s_chest, Radius, s_color, OwnIntensity * _fade, coreless));
        }

        IReadOnlyList<RemoteEntityView> others = world.RemoteEntities;
        ChunkWorld2D terrain = world.ChunkWorld;
        int added = 0;
        for (int i = 0; i < others.Count && added < MaxOthers; i++)
        {
            RemoteEntityView other = others[i];
            if (other.Kind != EntityKind.Player ||
                (other.MaxHealth > 0f && other.CurrentHealth <= 0f) ||
                !Reaches(in view, other.Position, Radius) ||
                terrain.Water.GetWaterDepthAt(other.Position) < WaterDepth.DeepFrom ||
                BoatAboard.Is(world, in other))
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
