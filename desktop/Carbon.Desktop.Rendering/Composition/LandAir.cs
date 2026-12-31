// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Composition;

/// <summary>The light and air of the biome under the hero, cross-faded; neutral where a world has its own.</summary>
internal sealed class LandAir
{
    private readonly BiomeMoodField _field = new();

    /// <summary>Gets the mood of the frame.</summary>
    public BiomeMood Mood { get; private set; } = BiomeMood.Neutral;

    /// <summary>Forgets the land of the world left behind.</summary>
    /// <param name="scene">The sky whose ambient light takes the mood's tint.</param>
    public void Reset(SceneSky scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        _field.Reset();
        this.Mood = BiomeMood.Neutral;
        scene.AmbientTint = this.Mood.AmbientTint;
    }

    /// <summary>Moves the cross-fade on and tints the ambient light by it.</summary>
    public void Advance(IWorldTerrainView terrain, ChunkWorld2D chunks, WorldSky sky, float dt)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(chunks);
        ArgumentNullException.ThrowIfNull(sky);
        if (_field.Advance(dt))
        {
            if (!BiomeLook.Has(terrain.WorldKind))
            {
                _field.Observe(BiomeMoodGroup.Plains);
            }
            else
            {
                Vector2 player = terrain.LocalPlayerInterpolatedPosition;
                int tx = (int)MathF.Floor(player.X / chunks.TileSize);
                int ty = (int)MathF.Floor(player.Y / chunks.TileSize);
                _field.Observe(chunks.Generator.SampleTile(tx, ty).Biome);
            }
        }

        // The depth of the night counts too: night vision lifts the darkness, not the hour.
        this.Mood = _field.Current(sky.Clock.Hour, MathF.Max(sky.Scene.Light.Night, sky.Scene.Light.NightDepth));
        sky.Scene.AmbientTint = this.Mood.AmbientTint;
    }
}
