// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Social.Notices;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Time;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Outposts;

/// <summary>A player's blow on a war banner, and what its fall brings (ADR-205 D5 to D7). Call under the world lock.</summary>
internal sealed class OutpostBanners(
    OutpostGarrisons garrisons,
    OutpostRaising raising,
    OutpostDocument settings,
    ChunkWorld2D chunkWorld,
    WorldPersistenceFlusher flusher,
    WorldSimulation simulation,
    PlayerRegistry players,
    WorldChatService notices,
    PlayerDeeds deeds,
    IWorldClock clock,
    ushort tickRate,
    float tileSize)
{
    private const int RefusalQuietSeconds = 4;

    private readonly Dictionary<ulong, ulong> _refusedUntil = [];

    /// <summary>Strikes the banner on the tile. <see langword="false"/> when the blow did nothing.</summary>
    public bool Strike(StructureStrikes strikes, PlayerState state, int tileX, int tileY, float damage)
    {
        if (!garrisons.TryGet(tileX, tileY, out OutpostPlace? place) || !place!.State.BannerIsOpen)
        {
            this.Refuse(state.Session.ConnectionId);
            return false;
        }

        _ = place.Fighters.Add(state.SourceCharacter.Id);
        if (damage <= 0f || !strikes.ByWorldRule(tileX, tileY, damage))
        {
            return false;
        }

        if (!chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile banner) || !banner.IsOccupied)
        {
            this.Fall(place);
        }

        return true;
    }

    private void Refuse(ulong connectionId)
    {
        ulong tick = clock.CurrentTick;
        if (!_refusedUntil.TryGetValue(connectionId, out ulong until) || tick >= until)
        {
            _refusedUntil[connectionId] = tick + SimulationTicks.CutOff(RefusalQuietSeconds, tickRate);
            notices.QueueSystemNoticeLocked(connectionId, SystemNoticeKind.BannerStillHeld, []);
        }
    }

    private void Fall(OutpostPlace place)
    {
        garrisons.NoteFighters(place);
        if (!place.State.TryFree())
        {
            return;
        }

        chunkWorld.MarkFallen(place.Site.TileX, place.Site.TileY);
        flusher.MarkTileDirty(place.Site.TileX, place.Site.TileY);
        raising.Withdraw(place);

        string[] args = [OutpostNames.Id(place.Site.Kind)];
        float reach = settings.NoticeTiles * tileSize;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (place.Fighters.Contains(state.SourceCharacter.Id))
            {
                deeds.RecordDeed(state, AchievementDeed.OutpostFreed, (uint)place.Site.Kind);
            }

            if (simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, place.Centre) <= reach * reach)
            {
                notices.QueueSystemNoticeLocked(pair.Key, SystemNoticeKind.OutpostFreed, args);
            }
        }
    }
}
