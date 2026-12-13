// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Application.Bounties;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class BountyAndWaystoneTests
{
    private sealed class FakeWaystoneWorld(
        string id,
        WorldKind kind,
        (int TileX, int TileY)? bed,
        IReadOnlyList<(int TileX, int TileY)> waystones) : IWaystoneWorldEndpoint
    {
        public string Id => id;
        public WorldKind Kind => kind;

        public bool TryFindOwnedBed(ulong ownerId, out int tileX, out int tileY)
        {
            if (bed is { } b)
            {
                tileX = b.TileX;
                tileY = b.TileY;
                return true;
            }

            tileX = 0;
            tileY = 0;
            return false;
        }

        public void CollectWaystones(ulong ownerId, List<(int TileX, int TileY)> results) =>
            results.AddRange(waystones);
    }

    [Fact]
    public async Task BountyService_DeterministicDailyContracts_AcceptKillAndClaim()
    {
        GameplayEntropy entropy = new(GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]), bootSalt: 1UL, tickRate: 30);
        InMemoryBountyStore store = new();
        BountyService service = new(entropy, store);
        Guid charId = Guid.NewGuid();

        IReadOnlyList<BountyContractTemplate> day5a = service.GetDailyContracts(5);
        IReadOnlyList<BountyContractTemplate> day5b = service.GetDailyContracts(5);
        day5a.Should().HaveCount(4);
        day5a.Should().BeEquivalentTo(day5b);

        (OpStatus acceptStatus, BountyContractEntry[] accepted) = await service.AcceptAsync(charId, 5, 0);
        acceptStatus.Should().Be(OpStatus.Ok);
        accepted[0].State.Should().Be(BountySlotState.Accepted);

        ushort targetId = day5a[0].TargetId;
        ushort reqCount = day5a[0].RequiredCount;
        for (int i = 0; i < reqCount - 1; i++)
        {
            IReadOnlyList<byte> done = await service.OnMonsterKilledAsync(charId, 5, targetId);
            done.Should().BeEmpty();
        }

        IReadOnlyList<byte> completed = await service.OnMonsterKilledAsync(charId, 5, targetId);
        completed.Should().Equal([0]);

        int awardedGold = 0;
        int awardedXp = 0;
        (OpStatus claimStatus, BountyContractEntry[] claimed, _) = await service.ClaimAsync(
            charId,
            5,
            0,
            grantRewards: (g, xp, _, _) =>
            {
                awardedGold = g;
                awardedXp = xp;
            });

        claimStatus.Should().Be(OpStatus.Ok);
        claimed[0].State.Should().Be(BountySlotState.Claimed);
        awardedGold.Should().BeGreaterThan(0);
        awardedXp.Should().BeGreaterThan(0);
    }

    [Fact]
    public void WaystoneTravelService_HomeRecallAndCycleFollowPriority()
    {
        FakeWaystoneWorld skyhaven = new("skyhaven", WorldKind.TownHub, null, []);
        FakeWaystoneWorld overworld = new("overworld", WorldKind.Overworld, (120, 80), [(50, 50), (200, 150)]);
        IWaystoneWorldEndpoint[] worlds = [skyhaven, overworld];

        WaystoneTravelService.TryResolveHomeRecall(worlds, 1UL, "skyhaven", (10, 10), out WaystoneDestination home).Should().BeTrue();
        home.Kind.Should().Be(WaystoneTargetKind.HomeBed);
        home.WorldId.Should().Be("overworld");
        (home.TileX, home.TileY).Should().Be((120, 80));

        WaystoneTravelService.TryResolveNextWaystoneCycle(worlds, 1UL, "overworld", 50, 50, "skyhaven", (10, 10), out WaystoneDestination step1).Should().BeTrue();
        (step1.TileX, step1.TileY).Should().Be((200, 150));

        WaystoneTravelService.TryResolveNextWaystoneCycle(worlds, 1UL, "overworld", 200, 150, "skyhaven", (10, 10), out WaystoneDestination step2).Should().BeTrue();
        step2.Kind.Should().Be(WaystoneTargetKind.HomeBed);
    }

    [Fact]
    public void StatusDurationWard_DungeonWardHalvesDebuffs()
    {
        StatusDurationWard ward = new() { HasDungeonWard = true, Blindness = 0.55f };
        ward.ScaleFor("poisoned").Should().BeApproximately(0.5f, 0.001f);
        ward.ScaleFor("bleeding").Should().BeApproximately(0.5f, 0.001f);
        ward.ScaleFor("weakness").Should().BeApproximately(0.5f, 0.001f);
        ward.ScaleFor("blindness").Should().BeApproximately(0.225f, 0.001f);
    }

    [Fact]
    public void ItemCatalog_LoadsAdr077PotionsAndMeals()
    {
        ItemCatalog catalog = ItemRules.LoadShippedDefaults().ItemCatalog;
        catalog.TryGetByCode("night_vision_potion", out ItemCatalogEntry? nv).Should().BeTrue();
        nv!.GrantsStatusEffect.Should().Be("night_vision");

        catalog.TryGetByCode("antidote_tonic", out ItemCatalogEntry? antidote).Should().BeTrue();
        antidote!.CleansesStatusEffects.Should().Contain("poisoned");

        catalog.TryGetByCode("home_recall_scroll", out ItemCatalogEntry? recall).Should().BeTrue();
        recall!.Id.Should().Be(362U);
    }
}
