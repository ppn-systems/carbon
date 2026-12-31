// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common.Seasons;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Festivals;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>The hats the monsters of a festival wear.</summary>
internal sealed class FestivalHatPainter(IArtInUse art)
{
    private static readonly ColorRgba s_hatRed = new(214, 40, 57, 255);
    private static readonly ColorRgba s_hatWhite = new(248, 250, 252, 255);
    private static readonly ColorRgba s_hatGold = new(250, 204, 21, 255);
    private static readonly ColorRgba s_hatStraw = new(222, 184, 116, 255);
    private static readonly ColorRgba s_hatDark = new(46, 30, 66, 255);
    private static readonly ColorRgba s_hatOrange = new(249, 115, 22, 255);

    /// <summary>
    /// Puts the festival's hat on a monster that wears its costume, at <paramref name="seat"/>: where its head was just
    /// drawn, or <see langword="null"/> when the figure was not.
    /// </summary>
    public void DrawCostume(GeometryBatch batch, IWorldReadModel world, in RemoteEntityView remote, Vector2? seat)
    {
        SeasonKind season = FestivalHat.WornBy(world.Season, in remote);
        IVectorArtLibrary? library = art.Library;
        if (season == SeasonKind.None || seat is not { } brim ||
            ArrivalBeats.IsArriving(remote.Rank, remote.ArrivalSeconds) ||
            library is null || !library.TryGetMonster(remote.ArchetypeId, out CompiledVectorRig? rig))
        {
            return;
        }

        (_, float spawnScale) = MonsterSpawnPose.Sample(remote.SpawnAgeSeconds);
        float height = ActorClipResolver.DrawnHeight(rig, in remote) * spawnScale;
        DrawHat(batch, season, brim, FestivalHat.ScaleFor(height));
    }

    private static void DrawHat(GeometryBatch batch, SeasonKind season, Vector2 brim, float s)
    {
        Vector2 left = brim + new Vector2(-9f * s, 0f);
        Vector2 right = brim + new Vector2(9f * s, 0f);
        float rise = FestivalHat.Rise(season) * s;
        switch (season)
        {
            case SeasonKind.Christmas:
                Vector2 tip = brim + new Vector2(8f * s, (3f * s) - rise);
                batch.FillTriangle(left, right, tip, s_hatRed);
                batch.FillRectangle(new RectangleF(left.X - s, brim.Y - (1.5f * s), 20f * s, 4f * s), s_hatWhite);
                batch.FillCircle(tip, 3f * s, s_hatWhite, 12);
                break;
            case SeasonKind.Halloween:
                batch.FillRectangle(new RectangleF(left.X - (3f * s), brim.Y - s, 24f * s, 3f * s), s_hatDark);
                batch.FillTriangle(left, right, brim + new Vector2(-4f * s, -rise), s_hatDark);
                batch.FillRectangle(new RectangleF(left.X + (3f * s), brim.Y - (4f * s), 12f * s, 3f * s), s_hatOrange);
                break;
            case SeasonKind.Tet:
                batch.FillTriangle(left - new Vector2(2f * s, 0f), right + new Vector2(2f * s, 0f), brim + new Vector2(0f, (3f * s) - rise), s_hatRed);
                batch.FillCircle(brim + new Vector2(0f, (3f * s) - rise), 3f * s, s_hatGold, 12);
                break;
            case SeasonKind.HungKings:
                batch.FillTriangle(left - new Vector2(3f * s, 0f), right + new Vector2(3f * s, 0f), brim + new Vector2(0f, -rise), s_hatStraw);
                batch.DrawLine(left, right, s_hatRed, 2f * s);
                break;
            case SeasonKind.MidAutumn:
                Vector2 moon = brim + new Vector2(0f, (7f * s) - rise);
                batch.FillCircle(moon, 6f * s, s_hatGold, 16);
                batch.DrawCircle(moon, 6f * s, s_hatRed, 16, 1.6f * s);
                break;
            case SeasonKind.None:
            default:
                break;
        }
    }
}
