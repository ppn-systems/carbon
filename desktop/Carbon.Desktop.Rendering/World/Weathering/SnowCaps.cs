// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// Fresh snow on top of what stands in a snow land: one or two rows of cells along the upper edge of a rock, a stump, a
/// bush or a crown, deeper on the left, at most <see cref="Columns"/> quads each. The edge of a drawing is found once and
/// kept; after that nothing allocates. SnowPine wears its own.
/// </summary>
internal sealed class SnowCaps
{
    public const int Columns = 6;

    private const float Cell = PuddleSpot.Cell;
    private const float Lies = 0.2f;
    private const float Deep = 0.6f;

    private static readonly ColorRgba s_snow = new(0xEE, 0xF4, 0xFC, 255);
    private static readonly ColorRgba s_shade = new(0xC4, 0xCE, 0xE4, 255);

    private readonly Dictionary<CompiledVectorShape[], UpperEdge> _edges = new(ReferenceEqualityComparer.Instance);

    /// <summary>Gets or sets how much fresh snow lies, 0 to 1.</summary>
    public float Snow { get; set; }

    /// <summary>Caps a standing rock, bush or stump.</summary>
    public void OnBody(GeometryBatch batch, ChunkWorld2D world, in MapProp prop, IVectorArtLibrary? art, Vector2 shake)
    {
        bool holds = prop.GrowthStage == TreeGrowthStage.Stump || prop.Category == PropCategory.Mineral
            || prop.Type is MapPropKind.Bush or MapPropKind.DryBush;
        if (holds && this.LiesAt(world, in prop)
            && VectorPropRenderer.TryGetBodyDrawing(in prop, art, out CompiledVectorShape[] shapes, out Vector2 origin, out Vector2 scale))
        {
            this.Draw(batch, shapes, origin + shake, scale, 255);
        }
    }

    /// <summary>Caps what is left of a felled or mined prop.</summary>
    public void OnRemnant(GeometryBatch batch, ChunkWorld2D world, in MapProp prop, IVectorArtLibrary? art)
    {
        if (prop.GrowthStage == TreeGrowthStage.Mature && this.LiesAt(world, in prop)
            && VectorPropRenderer.TryGetRemnantDrawing(in prop, art, out CompiledVectorShape[] shapes, out Vector2 origin, out Vector2 scale))
        {
            this.Draw(batch, shapes, origin, scale, 255);
        }
    }

    /// <summary>Caps a crown, as faded as the crown is.</summary>
    public void OnCrown(
        GeometryBatch batch, ChunkWorld2D world, in MapProp prop, IVectorArtLibrary? art, float sway, byte alpha)
    {
        if (this.LiesAt(world, in prop)
            && VectorPropRenderer.TryGetCrownDrawing(in prop, art, out CompiledVectorShape[] shapes, out Vector2 origin, out Vector2 scale))
        {
            this.Draw(batch, shapes, origin + new Vector2(sway, 0f), scale, alpha);
        }
    }

    private bool LiesAt(ChunkWorld2D world, in MapProp prop)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (this.Snow < Lies || prop.Type == MapPropKind.SnowPine)
        {
            return false;
        }

        int tx = (int)MathF.Floor(prop.WorldPositionX / world.TileSize);
        int ty = (int)MathF.Floor(prop.WorldPositionY / world.TileSize);
        return SnowLand.Is(world.PeekTileAtWorld(tx, ty).Biome);
    }

    private void Draw(GeometryBatch batch, CompiledVectorShape[] shapes, Vector2 origin, Vector2 scale, byte alpha)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!_edges.TryGetValue(shapes, out UpperEdge? edge))
        {
            edge = UpperEdge.Of(shapes);
            _edges.Add(shapes, edge);
        }

        byte shows = (byte)(alpha * MathF.Min(1f, (this.Snow - Lies) * 4f));
        float width = edge.Width * MathF.Abs(scale.X);
        for (int i = 0; i < Columns; i++)
        {
            // Columns are read from the left of the screen, whichever way the art faces.
            int column = scale.X < 0f ? Columns - 1 - i : i;
            float top = edge.Top(column);
            if (float.IsNaN(top))
            {
                continue;
            }

            float centre = origin.X + (edge.Centre(column) * scale.X);
            Vector2 at = WildPixels.Snap(new Vector2(centre - (width * 0.5f), origin.Y + (top * scale.Y)), Cell);
            float span = MathF.Max(Cell, MathF.Round(width / Cell) * Cell);
            batch.FillRectangle(new RectangleF(at.X, at.Y, span, Cell), s_snow.WithAlpha(shows));
            if (this.Snow >= Deep && i < Columns / 2)
            {
                batch.FillRectangle(new RectangleF(at.X, at.Y + Cell, span, Cell), s_shade.WithAlpha(shows));
            }
        }
    }
}
