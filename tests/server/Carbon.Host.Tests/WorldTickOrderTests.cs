// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World;
using Carbon.Application.World.Hosting;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The order of a tick is behaviour: a step that moves shows up here. The scripted run pins what the steps do.</summary>
public sealed class WorldTickOrderTests
{
    private static readonly string[] s_locked =
    [
        "clock",
        "bounds",
        "move-inputs",
        "commands",
        "trade",
        "wandering-trader",
        "seasons",
        "wheel-spins",
        "furnace-commands",
        "furnaces",
        "chest-commands",
        "chests",
        "guild-vault-commits",
        "auction-commits",
        "mail-commits",
        "player-trade-commands",
        "player-trade",
        "duel-commands",
        "duels",
        "war-commands",
        "war",
        "chat-nearby",
        "chat-fees",
        "admin",
        "player-preparation",
        "lunar-events",
        "weather",
        "night",
        "rain",
        "monster-watch",
        "villager-rest",
        "stalking",
        "simulation",
        "status-pulses",
        "survival-events",
        "oxygen",
        "food-spoilage",
        "monster-attack-utilities",
        "map-study",
        "treasure-hunts",
        "treasure-prizes",
        "miner-caches",
        "base-defence",
        "world-boss",
        "world-boss-claims",
        "world-boss-status",
        "motherlode-packs",
        "great-rocks",
        "outposts",
        "sea-places",
        "spawned-monsters",
        "outpost-leaders",
        "monster-attack-phases",
        "projectiles",
        "journey-acts",
        "player-attacks",
        "pets",
        "building-jobs",
        "auto-doors",
        "siege",
        "lightning",
        "blasts",
        "despawns",
        "fishing",
        "harvest-saves",
        "tower-keeper",
        "tower",
        "rift",
        "rift-payouts",
        "prop-regrowth",
        "motherlode-regrowth",
        "player-upkeep",
        "shrines",
        "springs",
        "journeys",
        "rest-disturbed",
        "night-sleep",
        "linger",
        "rest-news",
        "player-observation",
        "clear-dirty",
        "swap-outbound",
    ];

    private static readonly string[] s_unlocked =
    [
        "outbound",
        "chat-invitations",
        "guild-war",
        "world-boss",
        "level-changes",
        "fast-travel",
        "arenas",
        "lifecycle-events",
    ];

    [Fact]
    public void Tick_UnderTheLock_RunsItsStepsInThisOrder()
    {
        AuthoritativeWorld world = TestWorld.Create(new TestSinks());

        Names(world.TickOrder.Locked).Should().Equal(s_locked);
    }

    [Fact]
    public void Tick_AfterTheLock_RunsItsStepsInThisOrder()
    {
        AuthoritativeWorld world = TestWorld.Create(new TestSinks());

        Names(world.TickOrder.Unlocked).Should().Equal(s_unlocked);
    }

    private static string[] Names(ReadOnlySpan<WorldStep> steps)
    {
        string[] names = new string[steps.Length];
        for (int i = 0; i < steps.Length; i++)
        {
            names[i] = steps[i].Name;
        }

        return names;
    }
}
