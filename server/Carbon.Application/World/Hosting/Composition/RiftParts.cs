// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Arenas;
using Carbon.Application.World.Rift;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the Rift Keeper's desk of a world and, in the rift world, the rifts (ADR-106).</summary>
internal sealed class RiftParts
{
    public RiftParts(WorldBlueprint built, ArenaGrounds arenas)
    {
        this.Payouts = built.Ground.Shared.RiftPayouts;
        this.Desk = new RiftKeeperDesk(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Ground.Npcs, built.Character.BagLocks);
        if (!built.Ground.Traits.IsRift)
        {
            return;
        }

        ArenaTicks ticks = new(built.Ground.Clock, built.Dependencies.TickRate);
        this.Ticks = ticks;
        RiftRuns runs = new(built.Dependencies.TileSize);
        RiftBodies bodies = new(built.Ground.Simulation, built.Character.StatusEffects, built.Environment.Revival, built.Creature.Aggro);
        this.Fates = new RiftFates(runs, bodies, built.Ground.Tables, ticks);
        this.Effects = new RiftModifierEffects(built.Ground.Simulation, runs, this.Fates, ticks);
        this.Waves = new RiftWaves(arenas, built.Ground.Entropy, ticks, this.Effects);
        RiftReports reports = new(built.Ground.Outbound, ticks);
        this.Exits = new RiftExits(runs, this.Waves, reports, bodies, built.Ground.Players, arenas);
        RiftItemRewards items = new(
            built.Ground.Tables, built.Ground.RewardDelivery, built.Character.Changes, built.Character.BagLocks, built.Ground.Shared.SystemMail);
        RiftShare share = new(this.Payouts, built.Ground.RewardDelivery, built.Character.Changes, built.Character.Chat);
        RiftRewardService rewards = new(
            built.Character.RiftLedger, share, items, built.Character.PlayerDeeds, built.Ground.Players, arenas, built.Ground.Time);
        this.Saves = new RiftProgressSaves(built.Character.RiftLedger, items, built.Ground.Logger);
        RiftDepartures departures = new(this.Exits, built.Ground.PartyShare, ticks);
        RiftMemberStep members = new(runs, built.Ground.Players, bodies, this.Effects, built.Ground.Simulation, ticks);
        RiftCensus census = new(runs, built.Ground.Players, built.Ground.ActorsByNetworkId, built.Ground.Simulation, arenas, bodies, this.Effects);
        RiftRunStep step = new(built.Ground.Players, departures, members, this.Waves, rewards, this.Exits, reports);
        this.Rift = new RiftService(runs, census, step, built.Ground.Tables, ticks);
        this.Admission = new RiftAdmission(built.Gate, runs, this.Exits, built.Ground.Players, built.Ground.Tables, ticks);
        this.Draw = new RiftDraw(built.Ground.Entropy, built.Ground.Clock, built.Ground.Time, built.Ground.Tables);
    }

    internal RiftPayouts Payouts { get; }

    internal RiftKeeperDesk Desk { get; }

    internal RiftService? Rift { get; }

    internal RiftAdmission? Admission { get; }

    internal RiftFates? Fates { get; }

    internal RiftExits? Exits { get; }

    internal RiftModifierEffects? Effects { get; }

    internal RiftProgressSaves? Saves { get; }

    internal RiftDraw? Draw { get; }

    internal RiftWaves? Waves { get; }

    internal ArenaTicks? Ticks { get; }
}
