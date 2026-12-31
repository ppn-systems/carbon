// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Painting;
using Carbon.Economy.Seasons;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Festivals;

/// <summary>
/// The decorations of a festival in town. They exist only here: they are never part of the map, so nothing is left when
/// the event ends.
/// </summary>
internal sealed class FestivalDecorationPainter(IArtInUse art)
{
    public void Draw(in WorldFrame frame, GeometryBatch batch, ISeasonSession festivals, IWorldTerrainView terrain)
    {
        SeasonKind season = festivals.View.Season;
        IVectorArtLibrary? library = art.Library;
        if (season == SeasonKind.None || terrain.WorldKind != WorldKind.TownHub || library is null ||
            festivals.Festivals.Get(season) is not { } festival)
        {
            return;
        }

        float tileSize = frame.TileSize;
        float scale = tileSize / 32f;
        SunShadow.State sun = frame.Sun;
        foreach (FestivalDecorationEntry spot in festival.Decorations.AsSpan())
        {
            if (!library.TryGetStructure(spot.StructureType, out CompiledStructureArt? structure))
            {
                continue;
            }

            // One and a half tiles, standing on the bottom edge of its tile.
            Vector2 origin = new((spot.X - 0.25f) * tileSize, (spot.Y - 0.5f) * tileSize);
            ContactShadow.DrawProp(batch, in sun, new Vector2((spot.X + 0.5f) * tileSize, (spot.Y + 0.9f) * tileSize), tileSize * 0.34f);
            ShapeListPainter.Draw(batch, structure.Shapes, origin, scale * 1.5f, scale * 1.5f);
        }
    }
}
