// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Economy.Seasons;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Rendering.World.Actors;

namespace Carbon.Desktop.Rendering.World;

public sealed partial class WorldSceneRenderer
{
    private static readonly ColorRgba s_hatRed = new(214, 40, 57, 255);
    private static readonly ColorRgba s_hatWhite = new(248, 250, 252, 255);
    private static readonly ColorRgba s_hatGold = new(250, 204, 21, 255);
    private static readonly ColorRgba s_hatStraw = new(222, 184, 116, 255);
    private static readonly ColorRgba s_hatDark = new(46, 30, 66, 255);
    private static readonly ColorRgba s_hatOrange = new(249, 115, 22, 255);

    // Decorations exist only here: they are never part of the map, so nothing is left when the event ends.
    private void DrawFestivalDecorations(IWorldReadModel world, float tileSize)
    {
        SeasonKind season = world.Season.View.Season;
        IVectorArtLibrary? library = _art;
        if (season == SeasonKind.None || world.WorldKind != WorldKind.TownHub || library is null ||
            world.Season.Festivals.Get(season) is not { } festival)
        {
            return;
        }

        float scale = tileSize / 32f;
        BonePose pose = BonePose.Identity;
        foreach (FestivalDecorationEntry spot in festival.Decorations.AsSpan())
        {
            if (!library.TryGetStructure(spot.StructureType, out CompiledStructureArt? art))
            {
                continue;
            }

            // One and a half tiles, standing on the bottom edge of its tile.
            Vector2 origin = new((spot.X - 0.25f) * tileSize, (spot.Y - 0.5f) * tileSize);
            GroundPass.DrawPropShadow(_geometryBatch, in _sun, new Vector2((spot.X + 0.5f) * tileSize, (spot.Y + 0.9f) * tileSize), tileSize * 0.34f);
            CompiledVectorShape[] shapes = art.Shapes;
            for (int i = 0; i < shapes.Length; i++)
            {
                RigShapePainter.DrawShapeAt(_geometryBatch, in shapes[i], in pose, origin, scale * 1.5f, scale * 1.5f, hitFlash: 0f, alpha: 255);
            }
        }
    }

    private void DrawFestivalCostume(IWorldReadModel world, in RemoteEntityView remote)
    {
        SeasonKind season = world.Season.View.Season;
        IVectorArtLibrary? library = _art;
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
        this.DrawFestivalHat(season, brim, Math.Max(1f, height / 34f));
    }

    private void DrawFestivalHat(SeasonKind season, Vector2 brim, float s)
    {
        Vector2 left = brim + new Vector2(-9f * s, 0f);
        Vector2 right = brim + new Vector2(9f * s, 0f);
        switch (season)
        {
            case SeasonKind.Christmas:
                Vector2 tip = brim + new Vector2(8f * s, -14f * s);
                _geometryBatch.FillTriangle(left, right, tip, s_hatRed);
                _geometryBatch.FillRectangle(new RectangleF(left.X - s, brim.Y - (1.5f * s), 20f * s, 4f * s), s_hatWhite);
                _geometryBatch.FillCircle(tip, 3f * s, s_hatWhite, 12);
                break;
            case SeasonKind.Halloween:
                _geometryBatch.FillRectangle(new RectangleF(left.X - (3f * s), brim.Y - s, 24f * s, 3f * s), s_hatDark);
                _geometryBatch.FillTriangle(left, right, brim + new Vector2(-4f * s, -18f * s), s_hatDark);
                _geometryBatch.FillRectangle(new RectangleF(left.X + (3f * s), brim.Y - (4f * s), 12f * s, 3f * s), s_hatOrange);
                break;
            case SeasonKind.Tet:
                _geometryBatch.FillTriangle(left - new Vector2(2f * s, 0f), right + new Vector2(2f * s, 0f), brim + new Vector2(0f, -10f * s), s_hatRed);
                _geometryBatch.FillCircle(brim + new Vector2(0f, -10f * s), 3f * s, s_hatGold, 12);
                break;
            case SeasonKind.HungKings:
                _geometryBatch.FillTriangle(left - new Vector2(3f * s, 0f), right + new Vector2(3f * s, 0f), brim + new Vector2(0f, -9f * s), s_hatStraw);
                _geometryBatch.DrawLine(left, right, s_hatRed, 2f * s);
                break;
            case SeasonKind.MidAutumn:
                _geometryBatch.FillCircle(brim + new Vector2(0f, -6f * s), 6f * s, s_hatGold, 16);
                _geometryBatch.DrawCircle(brim + new Vector2(0f, -6f * s), 6f * s, s_hatRed, 16, 1.6f * s);
                break;
            case SeasonKind.None:
            default:
                break;
        }
    }

    private void DrawFireworks(IWorldReadModel world, in Matrix4x4 viewProj)
    {
        Span<FireworkView> shots = stackalloc FireworkView[FireworkLights.Shots];
        int count = world.Season.CopyFireworks(shots);
        if (count == 0)
        {
            return;
        }

        _geometryBatch.Begin(viewProj);
        for (int i = 0; i < count; i++)
        {
            FireworkRenderer.Draw(_geometryBatch, in shots[i], this.Feel.ReduceFlashes);
        }

        _geometryBatch.End();
    }
}
