// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Festivals;

/// <summary>The hats the monsters of a festival wear.</summary>
internal sealed class FestivalHatPainter(LoadedArt art)
{
    private static readonly ColorRgba s_hatRed = new(214, 40, 57, 255);
    private static readonly ColorRgba s_hatWhite = new(248, 250, 252, 255);
    private static readonly ColorRgba s_hatGold = new(250, 204, 21, 255);
    private static readonly ColorRgba s_hatStraw = new(222, 184, 116, 255);
    private static readonly ColorRgba s_hatDark = new(46, 30, 66, 255);
    private static readonly ColorRgba s_hatOrange = new(249, 115, 22, 255);

    /// <summary>Puts the festival's hat on a monster that wears its costume.</summary>
    public void DrawCostume(GeometryBatch batch, IWorldReadModel world, in RemoteEntityView remote)
    {
        SeasonKind season = world.Season.View.Season;
        IVectorArtLibrary? library = art.Library;
        if (season == SeasonKind.None || remote.Kind != EntityKind.Monster ||
            remote.ArchetypeId != world.Season.Festivals.Get(season)?.CostumeMonster ||
            ArrivalBeats.IsArriving(remote.Rank, remote.ArrivalSeconds) ||
            library is null || !library.TryGetMonster(remote.ArchetypeId, out CompiledVectorRig? rig))
        {
            return;
        }

        (_, float spawnScale) = MonsterSpawnPose.Sample(remote.SpawnAgeSeconds);
        float height = ActorClipResolver.DrawnHeight(rig, in remote) * spawnScale;
        float radius = remote.Radius > 0f ? remote.Radius : 7f;
        Vector2 brim = new(remote.Position.X, remote.Position.Y + radius - remote.JumpHeight - (height * 0.82f));
        DrawHat(batch, season, brim, Math.Max(1f, height / 34f));
    }

    private static void DrawHat(GeometryBatch batch, SeasonKind season, Vector2 brim, float s)
    {
        Vector2 left = brim + new Vector2(-9f * s, 0f);
        Vector2 right = brim + new Vector2(9f * s, 0f);
        switch (season)
        {
            case SeasonKind.Christmas:
                Vector2 tip = brim + new Vector2(8f * s, -14f * s);
                batch.FillTriangle(left, right, tip, s_hatRed);
                batch.FillRectangle(new RectangleF(left.X - s, brim.Y - (1.5f * s), 20f * s, 4f * s), s_hatWhite);
                batch.FillCircle(tip, 3f * s, s_hatWhite, 12);
                break;
            case SeasonKind.Halloween:
                batch.FillRectangle(new RectangleF(left.X - (3f * s), brim.Y - s, 24f * s, 3f * s), s_hatDark);
                batch.FillTriangle(left, right, brim + new Vector2(-4f * s, -18f * s), s_hatDark);
                batch.FillRectangle(new RectangleF(left.X + (3f * s), brim.Y - (4f * s), 12f * s, 3f * s), s_hatOrange);
                break;
            case SeasonKind.Tet:
                batch.FillTriangle(left - new Vector2(2f * s, 0f), right + new Vector2(2f * s, 0f), brim + new Vector2(0f, -10f * s), s_hatRed);
                batch.FillCircle(brim + new Vector2(0f, -10f * s), 3f * s, s_hatGold, 12);
                break;
            case SeasonKind.HungKings:
                batch.FillTriangle(left - new Vector2(3f * s, 0f), right + new Vector2(3f * s, 0f), brim + new Vector2(0f, -9f * s), s_hatStraw);
                batch.DrawLine(left, right, s_hatRed, 2f * s);
                break;
            case SeasonKind.MidAutumn:
                batch.FillCircle(brim + new Vector2(0f, -6f * s), 6f * s, s_hatGold, 16);
                batch.DrawCircle(brim + new Vector2(0f, -6f * s), 6f * s, s_hatRed, 16, 1.6f * s);
                break;
            case SeasonKind.None:
            default:
                break;
        }
    }
}
