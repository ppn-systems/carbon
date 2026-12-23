// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.World;
using Carbon.Application.World.Actors;
using Carbon.Contracts.Entities;
using Carbon.Economy.Config;
using Carbon.Maps.Building;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World;

// The auction house (ADR-086): the rules live in AuctionWorldService.
public sealed partial class AuthoritativeWorld : IAuctionWorld
{
    /// <summary>Gets the auction house terms of the active economy.</summary>
    public AuctionConfig AuctionTerms => _economy?.Config.Auction ?? new AuctionConfig();

    /// <inheritdoc/>
    public ValueTask PrepareAuctionAsync(AuctionTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _auction.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteAuctionAsync(AuctionTicket ticket, bool committed) => _auction.CompleteAsync(ticket, committed);

    private bool IsNearAuctioneerLocked(Vector2 position)
    {
        foreach (KeyValuePair<ulong, NpcActorProfile> actor in _actorsByNetworkId)
        {
            if (actor.Value.Kind == EntityKind.Npc && (_npcs.GetSpec(actor.Value.ArchetypeId).Capabilities & NpcCapabilities.Auction) != 0 &&
                _simulation.TryGetEntityByNetworkId(actor.Key, out Entity npc) && _simulation.Entities.HasTransform(npc) &&
                Vector2.DistanceSquared(position, _simulation.Entities.GetTransform(npc).Position) <= StationReach.NpcPx * StationReach.NpcPx)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsPerishableFoodLocked(uint itemId) =>
        _needs.TryGetFoodCode(itemId, out string code) && _needs.Food.TryGetIndex(code, out int index) && _needs.Food.Get(index).IsPerishable;
}
