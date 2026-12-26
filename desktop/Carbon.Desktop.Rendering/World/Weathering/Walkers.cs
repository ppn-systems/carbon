// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>The players and villagers of the view that stand in snow land, nearest to the hero first. Allocation-free.</summary>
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

    public void Collect(IWorldReadModel world, IVectorArtLibrary? art, in RectangleF view, bool previewDowned, float time)
    {
        ArgumentNullException.ThrowIfNull(world);
        this.Count = 0;
        if (world.WorldKind == Carbon.Contracts.Common.WorldKind.Dungeon)
        {
            return;
        }

        Vector2 hero = world.LocalPlayerInterpolatedPosition;
        if (ActorFooting.TryLocal(world, world.LocalPlayer, art, previewDowned, time, out ActorFooting own))
        {
            bool fallen = previewDowned || WorldActorRenderer.IsLocalFallen(world);
            this.Add(world, Hero, in own, world.LocalFacingDirection, player: true, fallen, 0f);
        }

        for (int i = 0; i < world.RemoteEntities.Count; i++)
        {
            RemoteEntityView remote = world.RemoteEntities[i];
            if (remote.Kind is not (EntityKind.Player or EntityKind.Npc) || !Contains(in view, remote.Position))
            {
                continue;
            }

            ActorFooting footing = ActorFooting.Remote(world, in remote, art);
            bool fallen = remote.MaxHealth > 0f && remote.CurrentHealth <= 0f;
            this.Add(world, remote.NetworkId, in footing, remote.FacingDirection, remote.Kind == EntityKind.Player, fallen,
                Vector2.DistanceSquared(hero, remote.Position));
        }
    }

    private void Add(
        IWorldReadModel world, ulong id, in ActorFooting footing, Vector2 facing, bool player, bool fallen, float distance)
    {
        int tx = (int)MathF.Floor(footing.Foot.X / world.ChunkWorld.TileSize);
        int ty = (int)MathF.Floor(footing.Foot.Y / world.ChunkWorld.TileSize);
        if (!SnowLand.Is(world.ChunkWorld.PeekTileAtWorld(tx, ty).Biome) || world.ChunkWorld.Buildings.Roofs.IsRoofedAt(tx, ty))
        {
            return;
        }

        bool onFoot = player && !fallen && footing.IsGrounded && !footing.IsRiding && footing.Jump <= 0.5f && !footing.OnWaterTile;
        Walker walker = new(
            id,
            footing.Foot,
            footing.Foot - new Vector2(0f, (footing.Height * MouthShare) + footing.Jump),
            facing,
            onFoot,
            !fallen);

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

    private static bool Contains(in RectangleF view, Vector2 at) =>
        at.X >= view.X - Margin && at.X <= view.X + view.Width + Margin && at.Y >= view.Y - Margin && at.Y <= view.Y + view.Height + Margin;
}
