// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Social.Notices;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Time;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Outposts;

/// <summary>What a fallen banner brings (ADR-205 D6, D7). Call under the world lock.</summary>
internal sealed class OutpostFall(
    OutpostGarrisons garrisons,
    OutpostRaising raising,
    OutpostSpoils spoils,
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
    // How long the guards are seen running before they are gone.
    private const int FleeSeconds = 6;

    /// <summary>Frees the place, once.</summary>
    public void Bring(OutpostPlace place)
    {
        garrisons.NoteFighters(place);
        if (!place.State.TryFree())
        {
            return;
        }

        OutpostSite site = place.Site;
        OutpostRuin.Release(chunkWorld, in site);
        this.Save(in site);
        spoils.Uncover(place);
        raising.Scatter(place);
        place.GoneAtTick = clock.CurrentTick + SimulationTicks.CutOff(FleeSeconds, tickRate);

        string[] args = [OutpostKinds.Id(place.Site.Kind)];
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

    // Every chunk the place reaches is saved: each holds the marks of its own tiles.
    private void Save(in OutpostSite site)
    {
        const int Reach = OutpostLayouts.Reach;
        foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(-Reach, -Reach), (Reach, -Reach), (-Reach, Reach), (Reach, Reach)])
        {
            flusher.MarkTileDirty(site.TileX + dx, site.TileY + dy);
        }
    }
}
