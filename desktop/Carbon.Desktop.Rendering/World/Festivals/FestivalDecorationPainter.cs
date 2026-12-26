// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Economy.Seasons;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Festivals;

/// <summary>
/// The decorations of a festival in town. They exist only here: they are never part of the map, so nothing is left when
/// the event ends.
/// </summary>
internal sealed class FestivalDecorationPainter(LoadedArt art)
{
    public void Draw(in WorldFrame frame, GeometryBatch batch)
    {
        SeasonKind season = frame.World.Season.View.Season;
        IVectorArtLibrary? library = art.Library;
        if (season == SeasonKind.None || frame.World.WorldKind != WorldKind.TownHub || library is null ||
            frame.World.Season.Festivals.Get(season) is not { } festival)
        {
            return;
        }

        float tileSize = frame.TileSize;
        float scale = tileSize / 32f;
        BonePose pose = BonePose.Identity;
        SunShadow.State sun = frame.Sun;
        foreach (FestivalDecorationEntry spot in festival.Decorations.AsSpan())
        {
            if (!library.TryGetStructure(spot.StructureType, out CompiledStructureArt? structure))
            {
                continue;
            }

            // One and a half tiles, standing on the bottom edge of its tile.
            Vector2 origin = new((spot.X - 0.25f) * tileSize, (spot.Y - 0.5f) * tileSize);
            GroundPass.DrawPropShadow(batch, in sun, new Vector2((spot.X + 0.5f) * tileSize, (spot.Y + 0.9f) * tileSize), tileSize * 0.34f);
            CompiledVectorShape[] shapes = structure.Shapes;
            for (int i = 0; i < shapes.Length; i++)
            {
                RigShapePainter.DrawShapeAt(batch, in shapes[i], in pose, origin, scale * 1.5f, scale * 1.5f, hitFlash: 0f, alpha: 255);
            }
        }
    }
}
