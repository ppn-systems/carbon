// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Raises an act's cells at its contact, in the colours of what stands or lies where the act goes.</summary>
internal sealed class ActContactEffects(IVectorArtLibrary? art)
{
    private static readonly ColorRgba s_soil = new(139, 90, 52, 255);

    private readonly ActContactClock _clock = new();

    /// <summary>Gets the cells.</summary>
    public ActCells Cells { get; } = new();

    /// <summary>Takes one actor's act this frame.</summary>
    /// <param name="actor">The actor's key.</param>
    /// <param name="action">The act as drawn.</param>
    /// <param name="terrain">The world, for what is hit.</param>
    /// <param name="foot">The actor's feet.</param>
    /// <param name="toward">The way the actor faces.</param>
    /// <param name="flying">Whether cells may fly: not at Low and not with Reduce Motion.</param>
    public void Observe(ulong actor, in ActionState action, IWorldTerrainView terrain, Vector2 foot, Vector2 toward, bool flying)
    {
        if (!_clock.Reaches(actor, in action) || !flying || toward.LengthSquared() <= 1e-4f)
        {
            return;
        }

        Vector2 way = Vector2.Normalize(toward);
        (ColorRgba hit, ColorRgba shade) = this.ColoursAt(terrain.ChunkWorld, foot + (way * terrain.ChunkWorld.TileSize));
        this.Cells.Burst(ActAnimations.ActOf(action.Kind), foot, way, hit, shade);
    }

    /// <summary>Advances the cells.</summary>
    public void Update(float dt) => this.Cells.Update(dt);

    /// <summary>Draws the cells.</summary>
    public void Draw(GeometryBatch batch, RoofCover? cover) => this.Cells.Draw(batch, cover);

    private (ColorRgba Hit, ColorRgba Shade) ColoursAt(ChunkWorld2D world, Vector2 at)
    {
        int x = (int)MathF.Floor(at.X / world.TileSize);
        int y = (int)MathF.Floor(at.Y / world.TileSize);
        if (world.Buildings.TryGetStructure(x, y, out StructureTile tile) && tile.IsOccupied)
        {
            return (PropChipColors.OfStructure(tile.Material, 0), PropChipColors.OfStructure(tile.Material, 1));
        }

        // Turned earth is the ground's colour with soil in it, so it stands out from the grass it lies on.
        ColorRgba ground = art is not null && art.TryGetBiome((byte)world.Ground.PeekTile(x, y).Biome, out CompiledBiomeArt? biome)
            ? biome.Ground.Color
            : s_soil;
        return (ColorRgba.MixOpaque(ground, s_soil, 0.5f), ColorRgba.MixOpaque(s_soil, new ColorRgba(40, 26, 18, 255), 0.5f));
    }
}
