// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social.Parties;
using Carbon.Application.World.Core;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Simulation.World;

namespace Carbon.Host.Tests;

/// <summary>A party gold split in a world without parties: the picker keeps every pile.</summary>
internal static class LonePartyGold
{
    public static PartyGold Create(WorldSimulation simulation, ICharacterChanges changes, BagReplicator replicator, IWorldClock clock) =>
        new(new PartyNearby(new PlayerRegistry(), simulation, new PartyShare(new Late<IPartyRoster>()), 32f), changes, replicator, clock);
}
