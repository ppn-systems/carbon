// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The steps of a tick, in the order of the world before prompt 165 split it (read from its source).</summary>
public sealed class WorldTickOrderTests
{
    private static readonly (string Name, string Call)[] s_locked =
    [
        ("clock", "_clock.Advance()"),
        ("bounds", "this.KeepPlayersInBoundsLocked()"),
        ("move-inputs", "_pendingMoveInputs.TryDequeue"),
        ("commands", "_commandExecutor.Drain("),
        ("trade", "_trade.DrainLocked()"),
        ("wandering-trader", "_wanderer.UpdateLocked("),
        ("seasons", "_seasons.UpdateLocked("),
        ("wheel-spins", "_luckyWheel.DrainSpinsLocked()"),
        ("furnace-commands", "_furnaces.DrainLocked()"),
        ("furnaces", "_furnaces.TickLocked("),
        ("chest-commands", "_chests.DrainLocked()"),
        ("chests", "_chests.TickLocked("),
        ("guild-vault-commits", "_guildVault.Commits.DrainLocked()"),
        ("auction-commits", "_auction.Commits.DrainLocked()"),
        ("mail-commits", "_mail.Commits.DrainLocked()"),
        ("player-trade-commands", "_playerTrade.DrainLocked()"),
        ("player-trade", "_playerTrade.TickLocked()"),
        ("duel-commands", "_duels.DrainLocked()"),
        ("duels", "_duels.TickLocked()"),
        ("war-commands", "this.War?.Inbox.DrainLocked()"),
        ("war", "this.War?.Round.TickLocked()"),
        ("chat-nearby", "_chat.DrainNearbyLookupsLocked()"),
        ("chat-fees", "_chat.DrainFeeChargesLocked()"),
        ("admin", "_admin.DrainLocked()"),
        ("player-movement", "this.PreparePlayerForTickLocked(kvp.Value, dt)"),
        ("lunar-events", "_environment.StepLunarEvents("),
        ("weather", "_weather.StepWeatherLocked()"),
        ("night", "_creatures.Spawner.TimeOfDayHours ="),
        ("rain", "_weather.ExtinguishInRainLocked()"),
        ("monster-watch", "this.WatchForPlayersLocked()"),
        ("villager-rest", "_villagerRest.RestUnloaded()"),
        ("simulation", "_simulation.Tick("),
        ("status-pulses", "_statusPulses.ProcessStatusPulsesLocked()"),
        ("survival-events", "_survival.ProcessSurvivalEventsLocked("),
        ("oxygen", "_oxygen.Step("),
        ("food-spoilage", "_survival.AdvanceFoodSpoilageLocked("),
        ("monster-attack-utilities", "_monsterSpawns.ProcessAttackUtilities()"),
        ("treasure", "_treasure.StepTreasureLocked()"),
        ("base-defence", "_baseDefence.StepDefenceLocked()"),
        ("world-boss", "_worldBoss.StepLocked()"),
        ("spawned-monsters", "_monsterSpawns.BindSpawned()"),
        ("monster-attack-phases", "_monsterSpawns.QueueAttackPhases()"),
        ("projectiles", "_projectiles.Step("),
        ("player-attacks", "_actions.Attack("),
        ("pets", "_petStep.StepLocked("),
        ("building-jobs", "_building.StepJobs("),
        ("auto-doors", "_doors.StepAutoDoorsLocked()"),
        ("siege", "_siege.Step()"),
        ("lightning", "_weather.StepLightningLocked("),
        ("despawns", "this.ProcessDespawnedEntitiesLocked()"),
        ("fishing", "_fishing.StepLocked()"),
        ("harvest-saves", "_fields?.Pace?.Step()"),
        ("tower", "_tower.StepTowerLocked()"),
        ("rift", "this.StepRiftLocked()"),
        ("prop-regrowth", "_propRegrowth.StepLocked()"),
        ("player-observation", "_replication.ReplicateTo("),
        ("shrines", "_shrines.StepLocked()"),
        ("linger", "_linger.StepLocked()"),
        ("clear-dirty", "_replication.ClearDirtyFlags()"),
        ("swap-outbound", "this.SwapOutboundBuffersLocked()"),
    ];

    private static readonly (string Name, string Call)[] s_unlocked =
    [
        ("outbound", "_outbound.Dispatch("),
        ("chat-invitations", "_invitations.Send("),
        ("guild-war", "_warfield.DispatchGuildWar()"),
        ("world-boss", "_worldBoss.Dispatch()"),
        ("level-changes", "_power.DispatchLevelChanges("),
        ("fast-travel", "_fastTravel.Dispatch()"),
        ("tower-saves", "this.DispatchTowerOutputs()"),
        ("lifecycle-events", "_lifecycleEvents.DrainAndDispatch("),
    ];

    [Fact]
    public void Tick_UnderTheLock_RunsItsStepsInThisOrder() =>
        InOrder("AuthoritativeWorld.TickAndAoi.cs", "public void StepFixedTick()", s_locked);

    [Fact]
    public void Tick_AfterTheLock_RunsItsStepsInThisOrder() =>
        InOrder("AuthoritativeWorld.Features.cs", "private void DispatchPendingTickOutputs()", s_unlocked);

    private static void InOrder(string file, string from, (string Name, string Call)[] steps)
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "AGENTS.md")))
        {
            root = root.Parent;
        }

        string source = File.ReadAllText(Path.Combine(root!.FullName, "server/Carbon.Application/World", file));
        int at = source.IndexOf(from, StringComparison.Ordinal);
        foreach ((string name, string call) in steps)
        {
            at.Should().BeGreaterThanOrEqualTo(0);
            at = source.IndexOf(call, at, StringComparison.Ordinal);
            at.Should().BeGreaterThan(0, "step {0} comes after the one before it", name);
        }
    }
}
