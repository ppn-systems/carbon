// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Entry;
using Carbon.Application.World.Players.Gear;
using Carbon.Application.World.Players.Joining;
using Carbon.Application.World.Players.Linger;
using Carbon.Application.World.Players.Steps;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes entry into the world of one world.</summary>
internal sealed class EntryParts
{
    public EntryParts(WorldBlueprint built)
    {
        PlayerEntryService entry = new(built.Ground.Simulation, built.Ground.Tables, built.Character.DerivedStats, built.Character.Needs, built.Character.StatusEffects, built.Ground.BagReplicator);
        AdmissionGate admission = new(built.Ground.Players, built.Lifecycle.Record, built.Lifecycle.Departure, built.Arena.WayHome);
        LookChoice looks = new(built.Ground.Tables, built.Ground.Time);
        PlayerExploration exploration = new(built.Ground.Traits, built.Ground.ChunkWorld, built.Character.Codex, built.Character.QuestGoals, built.Settlement.Population, built.Dependencies.TileSize);
        EntryDescription description = new(
            built.Dependencies.WorldId, new WorldSurface(built.Dependencies.WorldSeed, built.Dependencies.TileSize, built.Dependencies.Frequency, built.Dependencies.TickRate), built.Ground.Clock, built.Ground.Simulation, built.Ground.Traits);
        PlayerArrival arrival = new(
            built.Ground.DebugArrival,
            new Players.Entry.ArrivalSpot(built.Ground.DebugArrival, built.Ground.Traits, built.Ground.ChunkWorld, built.Dependencies.TileSize),
            new PlayerBodySpawner(built.Ground.ChunkWorld, built.Settlement.Population, built.Ground.Ids, built.Ground.Simulation, built.Ground.Traits, built.Creature.Creatures),
            entry);
        PlayerJoining joining = new(
            new PlayerRestore(built.Character.SkillTraining, built.Command.CreativeModes, built.Ground.Cooldowns, built.Ground.CooldownLedger, built.Ground.Time, built.Dependencies.TickRate),
            exploration,
            new PlayerRegistration(built.Ground.Players, built.Field.Handovers.GoldRoom, built.Arena.Warfield, built.Settlement.Replication),
            new PlayerGreeting(built.Settlement.BountyArrivals, built.Character.CodexSaver, built.Character.Codex, built.Character.QuestEntry, built.Command.ShrineNews),
            built.Character.Changes,
            built.Conflict.Spectators);
        PlayerWelcome welcome = new(
            built.Ground.Environment, built.Ground.Clock, built.Lifecycle.Night, built.Ground.Sinks.Environment, built.Character.CodexLoader, built.Treasure.HuntLoads,
            new EntryAnnouncement(built.Character.DerivedStats, () => built.Ground.Shared.LifecycleObserver.OrNull, built.Dependencies.WorldId));
        LingerRefresh refresh = new(
            exploration, built.Ground.BagReplicator, built.Character.QuestEntry, built.Command.ShrineNews, new LookChange(looks, built.Ground.Tables, built.Character.DerivedStats, built.Character.Changes));

        this.Admission = new PlayerAdmissionService(built.Gate, looks, admission, arrival, joining, description, welcome);
        this.Resume = new PlayerResumeService(
            built.Gate, built.Lifecycle.Linger, admission, new LingerReattach(built.Lifecycle.Linger, built.Ground.ChunkWorld, built.Settlement.Replication, built.Ground.Simulation), refresh, description,
            new PlayerReturn(built.Ground.Environment, built.Ground.Clock, built.Ground.Sinks.Environment, built.Character.CodexSender));
    }

    internal PlayerAdmissionService Admission { get; }

    internal PlayerResumeService Resume { get; }
}
