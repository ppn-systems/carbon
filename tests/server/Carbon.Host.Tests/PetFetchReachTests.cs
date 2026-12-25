// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Economy.Config;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A fetching pet sees every stack in reach, however many lie around (ADR-104 D4).</summary>
public sealed class PetFetchReachTests
{
    [Fact]
    public void Fetch_OwnersStackIsTheFarthestOfACrowd_IsStillBroughtIn()
    {
        GatheringRun run = new();
        run.Hero.Pets.TryAdd(101).Should().BeTrue();
        run.Hero.Pets.TryChoose(run.Hero.Pets.Count - 1).Should().BeTrue();
        WorldProbe.SetPet(run.Hero.Pets.Active!, level: 30);
        run.Step(5);
        Vector2 at = run.Position;
        LootClaim others = LootClaim.ForKill(new GroundLootConfig(), Guid.NewGuid(), 7UL, run.World.CurrentTick, 30);
        LootClaim own = LootClaim.ForKill(
            new GroundLootConfig(), run.Hero.SourceCharacter.Id, run.Hero.Session.PlayerNetworkId, run.World.CurrentTick, 30);
        ItemSlot theirs = GatheringRun.Stack("stone_chunk");
        ItemSlot mine = GatheringRun.Stack("wood_log", 3);

        // Far more of another's kill loot than one query takes, all of it nearer than the owner's.
        for (int i = 0; i < 40; i++)
        {
            run.World.GroundLoot.SpawnClaimed(at + new Vector2(60f, i % 8), in theirs, in others);
        }

        run.World.GroundLoot.SpawnClaimed(at + new Vector2(-120f, 0f), in mine, in own);
        run.Step(90);

        run.Hero.Inventory.CountItem(mine.ItemId).Should().Be(mine.Quantity);
        run.World.LyingLoot.Count.Should().Be(40);
    }
}
