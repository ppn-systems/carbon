// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Rift.Offers;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Application.World.Rift.Runs;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the Rift Keeper's desk of a world and, in the rift world, the rifts (ADR-106).</summary>
internal sealed class RiftParts
{
    public RiftParts(WorldBlueprint built, ArenaMonsters monsters, ArenaWayHome wayHome)
    {
        this.Payouts = built.Ground.Shared.RiftPayouts;
        this.Desk = new RiftKeeperDesk(
            built.Gate, built.Ground.Players, built.Ground.LivingPlayers, built.Ground.NpcReach, built.Character.BagLocks);
        if (!built.Ground.Traits.IsRift)
        {
            return;
        }

        WorldTicks ticks = new(built.Ground.Clock, built.Dependencies.TickRate);
        RiftRuns runs = new(built.Dependencies.TileSize);
        RiftBodies bodies = new(built.Ground.Simulation, built.Character.StatusEffects, built.Environment.Revival, built.Environment.FallenBody);
        this.Fates = new RiftFates(runs, bodies, built.Ground.Tables, ticks);
        this.Effects = new RiftModifierEffects(built.Ground.Simulation, runs, this.Fates, ticks);
        this.Waves = new RiftWaves(monsters, built.Defence.MonsterBirths, built.Ground.Entropy, ticks, this.Effects);
        RiftReports reports = new(built.Ground.Outbound, ticks);
        this.Exits = new RiftExits(runs, this.Waves, reports, bodies, built.Ground.Players, wayHome);
        RiftItemRewards items = new(
            built.Ground.Tables, built.Ground.RewardDelivery, built.Character.Changes, built.Character.BagLocks, built.Ground.Shared.SystemMail);
        RiftShare share = new(this.Payouts, built.Character.RiftLedger, built.Ground.RewardDelivery, built.Character.Changes, built.Character.Chat);
        RiftRewardService rewards = new(
            built.Character.RiftLedger, share, items, built.Character.PlayerDeeds, built.Ground.Players, wayHome, built.Ground.Time);
        this.Saves = new RiftProgressSaves(built.Character.RiftLedger, items, built.Ground.Logger);
        RiftDepartures departures = new(this.Exits, built.Ground.PartyShare, ticks);
        RiftMemberStep members = new(runs, built.Ground.Players, bodies, this.Effects, built.Ground.Simulation, ticks);
        RiftCensus census = new(runs, built.Ground.Players, built.Ground.ActorsByNetworkId, built.Ground.Simulation, wayHome, bodies, this.Effects);
        RiftRunStep step = new(built.Ground.Players, departures, members, this.Waves, rewards, this.Exits, reports);
        this.Rift = new RiftService(runs, census, step, built.Ground.Tables, ticks);
        this.Admission = new RiftAdmission(built.Gate, runs, this.Exits, built.Ground.Players, built.Ground.Tables, ticks);
        RiftDraw draw = new(built.Ground.Entropy, ticks, built.Ground.Time, built.Ground.Tables);
        this.Offers = new RiftOfferParts(built, this.Admission, draw, ticks);
    }

    internal RiftPayouts Payouts { get; }

    internal RiftKeeperDesk Desk { get; }

    internal RiftService? Rift { get; }

    internal RiftAdmission? Admission { get; }

    internal RiftFates? Fates { get; }

    internal RiftExits? Exits { get; }

    internal RiftModifierEffects? Effects { get; }

    internal RiftProgressSaves? Saves { get; }

    internal RiftOfferParts? Offers { get; }

    internal RiftWaves? Waves { get; }
}
