// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Items;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Primitives.Random;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Primitives;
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
    public async Task BountyService_EightTierRepeatableContracts_EnforcesTenTurnLimit_AndExclusiveMysteryRewards()
    {
        GameplayEntropy entropy = new(GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]), bootSalt: 1UL, tickRate: 30);
        InMemoryBountyStore store = new();
        BountyService service = new(entropy, store);
        Guid charId = Guid.NewGuid();

        // Query while Available: all 8 tiers must mask TargetId and RequiredCount to 0.
        (BountyContractEntry[] initial, byte initialTurns) = await service.QueryWithTurnsAsync(charId, 5);
        initialTurns.Should().Be(0);
        initial.Should().HaveCount(8);
        foreach (BountyContractEntry entry in initial)
        {
            entry.State.Should().Be(BountySlotState.Available);
            entry.TargetId.Should().Be(0);
            entry.RequiredCount.Should().Be(0);
        }

        // Accepting slot 0 (Wood) unseals its randomized monster and count within Wood range, consuming turn 1.
        (OpStatus acceptStatus, BountyContractEntry[] accepted) = await service.AcceptAsync(charId, 5, 0);
        acceptStatus.Should().Be(OpStatus.Ok);
        accepted[0].State.Should().Be(BountySlotState.Accepted);
        accepted[0].TargetId.Should().NotBe(0);
        BountyTierSpec woodSpec = BountyTierCatalog.ForSlot(0);
        accepted[0].RequiredCount.Should().BeInRange(woodSpec.MinCount, woodSpec.MaxCount);

        // Attempting to accept a second contract (slot 1) while slot 0 is active is refused.
        (OpStatus secondAcceptStatus, _) = await service.AcceptAsync(charId, 5, 1);
        secondAcceptStatus.Should().Be(OpStatus.Conflict);

        // Killing the unsealed target completes slot 0, still blocking slot 1 until claimed.
        ushort targetId = accepted[0].TargetId;
        ushort reqCount = accepted[0].RequiredCount;
        for (int i = 0; i < reqCount - 1; i++)
        {
            IReadOnlyList<byte> done = await service.OnMonsterKilledAsync(charId, 5, targetId);
            done.Should().BeEmpty();
        }

        IReadOnlyList<byte> completed = await service.OnMonsterKilledAsync(charId, 5, targetId);
        completed.Should().Equal([0]);

        (OpStatus whileCompletedStatus, _) = await service.AcceptAsync(charId, 5, 1);
        whileCompletedStatus.Should().Be(OpStatus.Conflict);

        (OpStatus claimStatus, BountyContractEntry[] claimed, BountyContractTemplate? claimedTemplate) = await service.ClaimAsync(charId, 5, 0);
        claimStatus.Should().Be(OpStatus.Ok);
        claimed[0].State.Should().Be(BountySlotState.Available, "claimed slot resets to Available so any rank can be repeated");
        claimedTemplate.Should().NotBeNull();
        AssertExclusiveMysteryReward(woodSpec, claimedTemplate!.Value);

        // Slot 0 can be accepted again (turn 2), and abandoning consumes the turn without refunding it.
        (OpStatus repeatAccept, _) = await service.AcceptAsync(charId, 5, 0);
        repeatAccept.Should().Be(OpStatus.Ok);
        (OpStatus abandonStatus, _) = await service.AbandonAsync(charId, 5, 0);
        abandonStatus.Should().Be(OpStatus.Ok);

        // Consume remaining turns (turns 3..10) via accept + abandon; 11th accept must be rejected.
        for (int turn = 3; turn <= BountyService.MaxDailyTurns; turn++)
        {
            (OpStatus sAccept, _) = await service.AcceptAsync(charId, 5, (byte)(turn % BountyService.DailySlotCount));
            sAccept.Should().Be(OpStatus.Ok);
            (OpStatus sAbandon, _) = await service.AbandonAsync(charId, 5, (byte)(turn % BountyService.DailySlotCount));
            sAbandon.Should().Be(OpStatus.Ok);
        }

        (_, byte turnsAfterTen) = await service.QueryWithTurnsAsync(charId, 5);
        turnsAfterTen.Should().Be(BountyService.MaxDailyTurns);

        (OpStatus eleventhStatus, _) = await service.AcceptAsync(charId, 5, 0);
        eleventhStatus.Should().Be(OpStatus.Conflict);
    }

    private static void AssertExclusiveMysteryReward(in BountyTierSpec spec, in BountyContractTemplate template)
    {
        int rewardKinds =
            (template.RewardGold > 0 ? 1 : 0) +
            (template.RewardDiamonds > 0 ? 1 : 0) +
            (template.RewardItemId != 0 ? 1 : 0);
        rewardKinds.Should().Be(1, "each completed bounty rolls exclusively Gold, Diamonds, or Lucky Spin Tickets");
        if (template.RewardGold > 0)
        {
            template.RewardGold.Should().BeInRange(spec.MinGold, spec.MaxGold);
        }
        else if (template.RewardDiamonds > 0)
        {
            template.RewardDiamonds.Should().BeInRange(spec.MinDiamonds, spec.MaxDiamonds);
        }
        else
        {
            template.RewardItemId.Should().Be(369);
            template.RewardItemCount.Should().BeInRange(spec.MinTickets, spec.MaxTickets);
        }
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

        catalog.TryGetByCode("lucky_spin_ticket", out ItemCatalogEntry? ticket).Should().BeTrue();
        ticket!.Id.Should().Be(369U);
    }

    [Fact]
    public async Task BountyService_PerCharacterRandomization_AndAbandonUnlocksOtherTiers()
    {
        GameplayEntropy entropy = new(GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]), bootSalt: 1UL, tickRate: 30);
        InMemoryBountyStore store = new();
        BountyService service = new(entropy, store);
        Guid charA = Guid.NewGuid();
        Guid charB = Guid.NewGuid();

        BountyContractTemplate[] templatesA = service.GetCharacterContracts(charA, 3);
        BountyContractTemplate[] templatesB = service.GetCharacterContracts(charB, 3);
        templatesA.Should().HaveCount(8);
        templatesB.Should().HaveCount(8);

        for (int i = 0; i < 8; i++)
        {
            BountyTierSpec spec = BountyTierCatalog.ForSlot(i);
            templatesA[i].RequiredCount.Should().BeInRange(spec.MinCount, spec.MaxCount);
            AssertExclusiveMysteryReward(spec, templatesA[i]);
        }

        (OpStatus acceptStatus, _) = await service.AcceptAsync(charA, 3, 2);
        acceptStatus.Should().Be(OpStatus.Ok);

        (OpStatus abandonStatus, BountyContractEntry[] abandoned) = await service.AbandonAsync(charA, 3, 2);
        abandonStatus.Should().Be(OpStatus.Ok);
        abandoned[2].State.Should().Be(BountySlotState.Available);
        abandoned[2].TargetId.Should().Be(0);

        (OpStatus acceptOtherStatus, BountyContractEntry[] acceptedOther) = await service.AcceptAsync(charA, 3, 3);
        acceptOtherStatus.Should().Be(OpStatus.Ok);
        acceptedOther[3].State.Should().Be(BountySlotState.Accepted);
        acceptedOther[3].TargetId.Should().NotBe(0);
    }

    [Fact]
    public void BountyService_AdvanceMonsterKillInMemory_PreservesAllConcurrentKills()
    {
        GameplayEntropy entropy = new(GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]), bootSalt: 1UL, tickRate: 30);
        InMemoryBountyStore store = new();
        BountyService service = new(entropy, store);
        Guid charId = Guid.NewGuid();
        const int day = 7;

        BountyContractTemplate template = service.GetCharacterContracts(charId, day)[0];
        BountyProgressRecord?[] slots = new BountyProgressRecord?[BountyService.DailySlotCount];
        BountyService.TryAcceptInMemory(charId, day, 0, slots, out _).Should().Be(OpStatus.Ok);
        BountyService.TryAcceptInMemory(charId, day, 1, slots, out _).Should().Be(OpStatus.Conflict);

        BountyProgressRecord[] updated = new BountyProgressRecord[BountyService.DailySlotCount];
        Span<byte> completed = stackalloc byte[BountyService.DailySlotCount];

        for (int i = 0; i < template.RequiredCount; i++)
        {
            int updatedCount = service.AdvanceMonsterKillInMemory(
                charId,
                day,
                template.TargetId,
                slots,
                updated,
                completed,
                out int completedCount);

            updatedCount.Should().Be(1);
            if (i < template.RequiredCount - 1)
            {
                completedCount.Should().Be(0);
                slots[0]!.State.Should().Be(BountySlotState.Accepted);
                slots[0]!.Progress.Should().Be((ushort)(i + 1));
            }
            else
            {
                completedCount.Should().Be(1);
                completed[0].Should().Be(0);
                slots[0]!.State.Should().Be(BountySlotState.Completed);
                slots[0]!.Progress.Should().Be(template.RequiredCount);
            }
        }
    }

    [Fact]
    public void StatusDurationWard_OfPlayer_UsesDataDrivenBlindnessWard()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        rules.ItemCatalog.TryGetByCode("soul_lantern", out ItemCatalogEntry? soulLantern).Should().BeTrue();
        soulLantern!.BlindnessWard.Should().BeGreaterThan(0f);

        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(0, new ItemSlot((ushort)soulLantern.Id, 1));
        StatusDurationWard ward = StatusDurationWard.Of(default, inv, 0, rules.Items, hasDungeonWard: false);
        ward.Blindness.Should().BeApproximately(soulLantern.BlindnessWard, 0.0001f);
        ward.ScaleFor(StatusEffectKeys.Blindness).Should().BeApproximately(1f - soulLantern.BlindnessWard, 0.0001f);
    }

    [Fact]
    public async Task WorldDirectory_HomeRecallScroll_ConsumesScrollAndRecallsPostTickWithoutException()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon_home_recall_{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchemaMigrator(factory).MigrateAsync();

            SqliteAccountStore accounts = new(factory);
            SqliteCharacterStore characters = new(factory);
            SqliteChunkDeltaStore chunkDeltas = new(factory);
            InMemoryBountyStore bountyStore = new();

            Guid accountId = Guid.NewGuid();
            _ = await accounts.TryCreateAsync(new AccountRecord(
                accountId,
                "recalluser",
                "RECALLUSER",
                Bytes32.Zero,
                [1, 2, 3, 4],
                DateTimeOffset.UtcNow,
                false));

            InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
            inv.SetSlot(0, new ItemSlot(362, 1));
            byte[] blob = InventoryBinaryCodec.Serialize(inv);

            Guid charId = Guid.NewGuid();
            CharacterRecord starter = new(
                charId,
                accountId,
                "RecallHero",
                1,
                new CharacterLook(1, 0, []),
                0f,
                0f,
                100f,
                100f,
                0,
                blob,
                DateTimeOffset.UtcNow,
                WorldId: "overworld");
            _ = await characters.TryCreateAsync(starter);

            WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
            {
                WorldId = template.WorldId,
                WorldKind = template.WorldKind,
                GeneratorKind = template.GeneratorKind,
                WorldSeed = template.WorldSeed,
                TileSize = template.TileSize,
                Frequency = template.Frequency,
                TickRate = 30,
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                BountyStore = bountyStore,
                OutboundSink = new NullOutboundSink(),
                Logger = NullLogger.Instance,
            });

            await directory.InitializeAllFromStoreAsync();

            const ulong connId = 77UL;
            directory.TryEnterWorld(connId, starter).Status.Should().Be(OpStatus.Ok);
            directory.TryGetPlayerContext(connId, out string initialWorld, out _).Should().BeTrue();
            initialWorld.Should().Be("overworld");

            directory.EnqueueAttackInput(connId, 0UL, Vector2.Zero, 0);
            Action stepAction = directory.StepFixedTick;
            stepAction.Should().NotThrow();

            List<(ushort SlotIndex, ItemSlot Slot)> bagAfter = [];
            directory.TryGetInventorySnapshot(connId, bagAfter).Should().BeTrue();
            bagAfter.Should().NotContain(s => s.SlotIndex == 0 && s.Slot.ItemId == 362);

            string currentWorld = initialWorld;
            for (int i = 0; i < 40 && !string.Equals(currentWorld, "skyhaven", StringComparison.Ordinal); i++)
            {
                await Task.Delay(25);
                _ = directory.TryGetPlayerContext(connId, out currentWorld, out _);
            }

            currentWorld.Should().Be("skyhaven");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }
}
