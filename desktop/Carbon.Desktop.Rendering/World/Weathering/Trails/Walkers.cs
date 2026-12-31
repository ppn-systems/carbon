// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Weathering.Trails;

/// <summary>
/// The players and villagers of the view that stand in the open on ground that keeps a print or in a snow land, nearest
/// to the hero first. Allocation-free.
/// </summary>
internal sealed class Walkers
{
    public const int Most = 16;

    /// <summary>The key of the hero, who has no replicated id.</summary>
    public const ulong Hero = ulong.MaxValue;

    private const float MouthShare = 0.62f;
    private const float Margin = 48f;

    private readonly Walker[] _walkers = new Walker[Most];
    private readonly float[] _distances = new float[Most];

    public int Count { get; private set; }

    public ReadOnlySpan<Walker> All => _walkers.AsSpan(0, this.Count);

    public void Collect(in FigureViews views, in HeroViews own, IVectorArtLibrary? art, in RectangleF view, bool previewDowned, float time)
    {
        this.Count = 0;
        if (views.Terrain.WorldKind == Carbon.Contracts.Common.Worlds.WorldKind.Dungeon)
        {
            return;
        }

        Vector2 hero = views.Terrain.LocalPlayerInterpolatedPosition;
        if (ActorFooting.TryLocal(views, own, own.Combat.LocalPlayer, art, previewDowned, time, out ActorFooting stood))
        {
            bool fallen = previewDowned || WorldActorRenderer.IsLocalFallen(own);
            this.Add(views.Terrain, Hero, in stood, own.Combat.Pose.Facing, fallen, 0f);
        }

        for (int i = 0; i < views.Terrain.RemoteEntities.Count; i++)
        {
            RemoteEntityView remote = views.Terrain.RemoteEntities[i];
            if (remote.Kind is not (EntityKind.Player or EntityKind.Npc) || !Contains(in view, remote.Position))
            {
                continue;
            }

            ActorFooting footing = ActorFooting.Remote(views, in remote, art);
            bool fallen = remote.MaxHealth > 0f && remote.CurrentHealth <= 0f;
            this.Add(views.Terrain, remote.NetworkId, in footing, remote.FacingDirection, fallen, Vector2.DistanceSquared(hero, remote.Position));
        }
    }

    private void Add(IWorldTerrainView terrain, ulong id, in ActorFooting footing, Vector2 facing, bool fallen, float distance)
    {
        int tx = (int)MathF.Floor(footing.Foot.X / terrain.ChunkWorld.TileSize);
        int ty = (int)MathF.Floor(footing.Foot.Y / terrain.ChunkWorld.TileSize);
        BiomeKind biome = terrain.ChunkWorld.Ground.PeekTile(tx, ty).Biome;
        bool snow = SnowLand.Is(biome);
        Soil soil = SoilRule.Of(biome);
        if (soil == Soil.None || terrain.ChunkWorld.Buildings.Roofs.IsRoofedAt(tx, ty))
        {
            return;
        }

        // A floor laid on the land keeps no print of it.
        bool laid = terrain.ChunkWorld.Buildings.TryGetStructure(tx, ty, out StructureTile under) && (under.Category == StructureCategory.Floor || under.Type == StructureKind.HotSpring);
        Walker walker = new(
            id,
            footing.Foot,
            footing.Foot - new Vector2(0f, (footing.Height * MouthShare) + footing.Jump),
            facing,
            TreadOf(in footing, fallen),
            laid ? Soil.None : soil,
            snow && !fallen);

        int at = this.Count;
        while (at > 0 && _distances[at - 1] > distance)
        {
            at--;
        }

        if (at >= Most)
        {
            return;
        }

        this.Count = Math.Min(Most, this.Count + 1);
        for (int i = this.Count - 1; i > at; i--)
        {
            _walkers[i] = _walkers[i - 1];
            _distances[i] = _distances[i - 1];
        }

        _walkers[at] = walker;
        _distances[at] = distance;
    }

    // Nobody who swims, wades, jumps or flies touches the ground; who rides touches it with their mount's hooves.
    private static Tread TreadOf(in ActorFooting footing, bool fallen)
    {
        if (fallen || !footing.IsGrounded || footing.Jump > 0.5f || footing.OnWaterTile || footing.Wade.IsWading)
        {
            return Tread.None;
        }

        return footing.IsRiding ? Tread.Hoof : Tread.Foot;
    }

    private static bool Contains(in RectangleF view, Vector2 at) =>
        at.X >= view.X - Margin && at.X <= view.X + view.Width + Margin && at.Y >= view.Y - Margin && at.Y <= view.Y + view.Height + Margin;
}
