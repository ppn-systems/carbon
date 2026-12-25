// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;
using Carbon.Contracts.Items;
using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Social;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Progression.Quests;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Host.Tests;

public sealed class WorldLockSplittingTests(ITestOutputHelper output)
{
    [Fact]
    public async Task StepFixedTick_DrainedCommands_DispatchOutboundAfterWorldLockIsReleased()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-lock-split-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchema(factory).EnsureAsync().ConfigureAwait(true);
            SqlCharacterStore characters = new(new SqliteDatabase(factory));
            SqlChunkDeltaStore chunkDeltas = new(new SqliteDatabase(factory));

            LockProbingOutboundSink sink = new();
            AuthoritativeWorld world = TestWorld.Create(sink, d => d with
            {
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            sink.AttachWorld(world);

            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            StarterGameCatalog.GrantStarterLoadout(bag, startingClass: 0);
            CharacterRecord hero = new(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "LockProbe",
                3,
                default,
                world.DefaultSpawnWorldPosition.X,
                world.DefaultSpawnWorldPosition.Y,
                100f,
                100f,
                0,
                InventoryBinaryCodec.Serialize(bag),
                ManualClock.DefaultStart,
                Potential: 100UL);
            world.TryEnterWorld(701UL, hero).Status.Should().Be(OpStatus.Ok);

            Task<WorldMutationOutcome> hotbar = world.SubmitSelectHotbarSlotAsync(701UL, 2).AsTask();
            Task<WorldMutationOutcome> move = world.SubmitMoveInventorySlotAsync(701UL, 0, 20, (ushort)StarterGameCatalog.WoodAxe).AsTask();
            Task<WorldMutationOutcome> point = world.SubmitAllocateCharacterPointAsync(701UL, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.MaxHealth, 1).AsTask();

            world.StepFixedTick();

            (await hotbar.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
            (await move.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
            (await point.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

            sink.OutboundCallsObserved.Should().BeGreaterThan(0);
            sink.LockContentionDetected.Should().BeFalse("outbound sinks must never be invoked while AuthoritativeWorld._gate is held");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task DirectTrySlotAndHotbarCalls_SteadyState_AllocateNothing()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-direct-alloc-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchema(factory).EnsureAsync().ConfigureAwait(true);
            SqlCharacterStore characters = new(new SqliteDatabase(factory));
            SqlChunkDeltaStore chunkDeltas = new(new SqliteDatabase(factory));

            AuthoritativeWorld world = TestWorld.Create(new NullOutboundSink(), d => d with
            {
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(true);

            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            StarterGameCatalog.GrantStarterLoadout(bag, startingClass: 0);
            CharacterRecord hero = new(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "ZeroAllocDirect",
                1,
                default,
                world.DefaultSpawnWorldPosition.X,
                world.DefaultSpawnWorldPosition.Y,
                100f,
                100f,
                0,
                InventoryBinaryCodec.Serialize(bag),
                ManualClock.DefaultStart);
            world.TryEnterWorld(702UL, hero).Status.Should().Be(OpStatus.Ok);

            AllocationResult window = AllocationProbe.Measure(500, warmupIterations: 1_000, i =>
            {
                _ = world.TrySelectHotbarSlot(702UL, 0);
                _ = world.TryMoveInventorySlot(702UL, PlayerInventoryLayout.ChestSlot, 20);
                _ = world.TryMoveInventorySlot(702UL, 20, PlayerInventoryLayout.ChestSlot);
                world.StepFixedTick();
            });

            output.WriteLine($"Direct TrySelectHotbarSlot + TryMoveInventorySlot(ChestSlot): {window}");
            window.Bytes.Should().Be(0, $"direct Try* handlers must snapshot via stack/pooled buffers with zero steady-state allocations ({window})");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    private sealed class LockProbingOutboundSink : IWorldOutboundSink
    {
        private AuthoritativeWorld? _world;

        public int OutboundCallsObserved { get; private set; }

        public bool LockContentionDetected { get; private set; }

        public void AttachWorld(AuthoritativeWorld world) => _world = world;

        private void ProbeWorldLockReleased()
        {
            this.OutboundCallsObserved++;
            if (_world is null || this.LockContentionDetected)
            {
                return;
            }

            if (_world.IsLockHeldByCurrentThread)
            {
                this.LockContentionDetected = true;
            }
        }

        public void SendEntitySpawn(ulong connectionId, in EntitySpawnSnapshot spawn) => this.ProbeWorldLockReleased();

        public void SendGuildWarStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.GuildWarStatusSnapshot status)
        {
        }

        public void SendEntityDespawn(ulong connectionId, ulong networkId) => this.ProbeWorldLockReleased();

        public void SendEntityDeltaBatch(ulong connectionId, ulong serverTick, uint lastProcessedClientTick, float selfX, float selfY, ReadOnlySpan<EntityDeltaEntry> entries) =>
            this.ProbeWorldLockReleased();

        public void SendEntityEquipmentChanged(ReadOnlySpan<ulong> recipientConnectionIds, ulong entityNetworkId, ushort headId, ushort chestId, ushort legsId, ushort feetId, ushort weaponId, byte weaponUpgrade, ulong power, float maxHealth = 0f, byte weaponEnchantLines = 0, ArmorVfxSnapshot armorFx = default) =>
            this.ProbeWorldLockReleased();

        public void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage) =>
            this.ProbeWorldLockReleased();

        public void SendBuildRefusal(ulong connectionId, OpStatus status) =>
            this.ProbeWorldLockReleased();

        public void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof) =>
            this.ProbeWorldLockReleased();

        public void SendConstructionChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte rotation, byte stage, byte size, float progress, bool isDeconstruction) =>
            this.ProbeWorldLockReleased();

        public void SendCombatHit(ReadOnlySpan<ulong> recipientConnectionIds, ulong attackerNetworkId, ulong defenderNetworkId, float damage, float remainingHealth, bool isCritical, bool isKilled) =>
            this.ProbeWorldLockReleased();

        public void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries) => this.ProbeWorldLockReleased();

        public void SendPlayerActed(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, PlayerAct act, ushort itemId, float aimX, float aimY) =>
            this.ProbeWorldLockReleased();

        public void SendSkillCastBroadcast(ReadOnlySpan<ulong> recipientConnectionIds, ulong casterNetworkId, byte abilitySlot, float aimX, float aimY) =>
            this.ProbeWorldLockReleased();

        public void SendEntityAttackPhase(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot) =>
            this.ProbeWorldLockReleased();

        public void SendInventorySlotChanged(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f, ulong enchantLines = 0UL, byte enchantCount = 0, ushort sockets = 0) =>
            this.ProbeWorldLockReleased();

        public void SendItemDurabilityAlert(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel) =>
            this.ProbeWorldLockReleased();

        public void SendPlayerStatsSync(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default) =>
            this.ProbeWorldLockReleased();

        public void SendDefenceStatus(ulong connectionId, in DefenceSnapshot status) => this.ProbeWorldLockReleased();

        public void SendFarmPlot(ReadOnlySpan<ulong> recipientConnectionIds, Carbon.Abstractions.World.Snapshots.FarmPlotSnapshot plot) => this.ProbeWorldLockReleased();

        public void SendShrineStatus(ulong connectionId, ShrinePhase phase, ushort blessingId, int[] tileXs, int[] tileYs) => this.ProbeWorldLockReleased();

        public void SendQuestStatus(ulong connectionId, CharacterQuest quest) => this.ProbeWorldLockReleased();

        public void SendFishingStatus(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId) => this.ProbeWorldLockReleased();

        public void SendRiftStatus(ulong connectionId, in RiftStatusSnapshot status) => this.ProbeWorldLockReleased();
        public void SendTowerStatus(ulong connectionId, in TowerStatusSnapshot status) => this.ProbeWorldLockReleased();
        public void SendWorldBossStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.WorldBossStatusSnapshot status) => this.ProbeWorldLockReleased();

        public void SendLightningWarning(ulong connectionId, float x, float y, ulong strikeTick) => this.ProbeWorldLockReleased();

        public void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount) => this.ProbeWorldLockReleased();

        public void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status) => this.ProbeWorldLockReleased();

        public void SendPlayerDeath(ulong connectionId, in PlayerDeathSnapshot death) => this.ProbeWorldLockReleased();

        public void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen) => this.ProbeWorldLockReleased();

        public void SendCodexStatus(ulong connectionId, in Carbon.Abstractions.World.Codex.WorldCodexOutcome snapshot) =>
            this.ProbeWorldLockReleased();

        public void SendCodexProgress(ulong connectionId, Carbon.Contracts.Items.CodexProgressKind kind, ushort targetId, uint newCount, ushort[] unlockedDropItemIds) =>
            this.ProbeWorldLockReleased();

        public void SendWalletSync(ulong connectionId, long gold, long diamonds, ulong sequence) => this.ProbeWorldLockReleased();

        public void SendTraderStock(ulong connectionId, in TraderStockSnapshot stock) => this.ProbeWorldLockReleased();

        public void SendFurnaceStatus(ulong connectionId, in FurnaceStatusSnapshot status) => this.ProbeWorldLockReleased();

        public void SendQuickStack(ulong connectionId, int moved) => this.ProbeWorldLockReleased();

        public void SendNearbyStorage(ulong connectionId, ushort[] itemIds, int[] totals) => this.ProbeWorldLockReleased();

        public void SendChestStatus(ulong connectionId, in ChestStatusSnapshot status) => this.ProbeWorldLockReleased();

        public void SendPlayerTradeInvite(ulong connectionId, in PlayerTradeInviteSnapshot invite) => this.ProbeWorldLockReleased();

        public void SendPetStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.PetStatusSnapshot status)
        {
        }

        public void SendDuelStatus(ulong connectionId, in DuelStatusSnapshot status) => this.ProbeWorldLockReleased();

        public void SendPlayerTradeStatus(ulong connectionId, in PlayerTradeStatusSnapshot status) => this.ProbeWorldLockReleased();

        public void SendChatMessage(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, ulong serverTick, bool isOutgoing) =>
            this.ProbeWorldLockReleased();

        public void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick) =>
            this.ProbeWorldLockReleased();

        public void SendSeasonStatus(ulong connectionId, SeasonKind season, long endsAtUnixSeconds) => this.ProbeWorldLockReleased();

        public void SendChatSettings(ulong connectionId, ushort worldFeeDiamonds) => this.ProbeWorldLockReleased();

        public void SendBlockedList(ulong connectionId, string[] names) => this.ProbeWorldLockReleased();

        public void SendEnhancementAnnouncement(ReadOnlySpan<ulong> recipientConnectionIds, string playerName, ushort itemId, EnhancementOutcome outcome, byte level) =>
            this.ProbeWorldLockReleased();

        public void SendCommandTree(ulong connectionId, string[] entries) => this.ProbeWorldLockReleased();

        public void SendCommandFeedback(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick) =>
            this.ProbeWorldLockReleased();

        public void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment) => this.ProbeWorldLockReleased();

        public void SendWorldZoneTransfer(ulong connectionId, in WorldTransferOutcome transfer) => this.ProbeWorldLockReleased();
    }
}
