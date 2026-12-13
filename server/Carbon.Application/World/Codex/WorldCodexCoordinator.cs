// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Codex;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Creatures.Definitions;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Slim application coordinator for per-character Codex tracking, Cosmetic Wardrobe orchestration,
/// and <see cref="ICodexStore"/> persistence (ADR-079, SRP).
/// </summary>
internal sealed class WorldCodexCoordinator : IWorldCodexService
{
    private const int BestiaryTier3Kills = 10;

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly ICodexStore? _store;
    private readonly ICodexOutboundSink _codexSink;
    private readonly OutboundTickBuffer _outbound;
    private readonly Func<ItemRules> _itemRules;
    private readonly Action<ulong> _broadcastLook;
    private readonly ILogger? _logger;
    private readonly CodexTransferCache? _transferCache;
    private readonly CodexCatalogMetadata _metadata = new();

    private readonly List<Task> _pendingHydrations = [];
    private readonly Dictionary<Guid, CharacterCodexRecord> _pendingLeaveRecords = new();

    /// <summary>Initializes a new instance of the <see cref="WorldCodexCoordinator"/> class.</summary>
    public WorldCodexCoordinator(
        Lock gate,
        PlayerRegistry players,
        ICodexStore? store,
        ICodexOutboundSink codexSink,
        OutboundTickBuffer outbound,
        Func<ItemRules> itemRules,
        MonsterCatalog? monsters,
        GameEconomy? economy,
        Action<ulong> broadcastLook,
        ILogger? logger,
        CodexTransferCache? transferCache = null)
    {
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _store = store;
        _codexSink = codexSink ?? throw new ArgumentNullException(nameof(codexSink));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _broadcastLook = broadcastLook ?? throw new ArgumentNullException(nameof(broadcastLook));
        _logger = logger;
        _transferCache = transferCache;

        _metadata.Rebuild(monsters, economy, _itemRules().ItemCatalog);
    }

    /// <summary>Rebuilds precomputed monster/item/drop lookup tables after config reload.</summary>
    public void RebuildMetadata(MonsterCatalog? monsters, GameEconomy? economy, ItemCatalog? items) =>
        _metadata.Rebuild(monsters, economy, items);

    /// <summary>Seeds initial biome/inventory codex state for <paramref name="player"/> under <c>_gate</c>.</summary>
    public void SeedEntryStateLocked(PlayerState player, BiomeKind spawnBiome)
    {
        ArgumentNullException.ThrowIfNull(player);

        _ = player.Codex.TryDiscoverBiome(spawnBiome);
        this.SeedInventoryItemsLocked(player);
        _ = player.Codex.EvaluateUnlockedTitles();
    }

    /// <summary>Starts async hydration for <paramref name="player"/> after <c>TryEnterWorld</c> releases <c>_gate</c>.</summary>
    public void StartHydration(PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(player);

        Task hydration = this.HydratePlayerAsync(player);
        lock (_pendingHydrations)
        {
            _pendingHydrations.Add(hydration);
        }
    }

    /// <summary>Waits for all in-flight codex hydration tasks (for deterministic tests).</summary>
    public async Task WaitForPendingHydrationsAsync()
    {
        Task[] snapshot;
        lock (_pendingHydrations)
        {
            if (_pendingHydrations.Count == 0)
            {
                return;
            }

            snapshot = [.. _pendingHydrations];
            _pendingHydrations.Clear();
        }

        await Task.WhenAll(snapshot).ConfigureAwait(false);
    }

    /// <summary>Zero-allocation monster kill hook called under <c>_gate</c>.</summary>
    public void RecordMonsterKillLocked(PlayerState killer, ushort archetypeId)
    {
        uint next = killer.Codex.RecordMonsterKill(
            archetypeId,
            _metadata.IsCavern(archetypeId),
            _metadata.IsBoss(archetypeId),
            _metadata.GetBossBit(archetypeId));
        if (next == 0U)
        {
            return;
        }

        ushort newlyUnlockedTitle = killer.Codex.EvaluateUnlockedTitles();
        _outbound.Pending.CodexProgresses.Add(new OutboundCodexProgress(
            killer.Session.ConnectionId,
            CodexProgressKind.MonsterKill,
            archetypeId,
            next,
            killer.Codex.UnlockedTitleMask,
            newlyUnlockedTitle));
    }

    /// <summary>Zero-allocation biome discovery hook called under <c>_gate</c>.</summary>
    public void RecordBiomeLocked(PlayerState player, BiomeKind biome)
    {
        if (!player.Codex.TryDiscoverBiome(biome))
        {
            return;
        }

        ushort newlyUnlockedTitle = player.Codex.EvaluateUnlockedTitles();
        _outbound.Pending.CodexProgresses.Add(new OutboundCodexProgress(
            player.Session.ConnectionId,
            CodexProgressKind.BiomeDiscovered,
            (byte)biome,
            1U,
            player.Codex.UnlockedTitleMask,
            newlyUnlockedTitle));
    }

    /// <summary>Zero-allocation item discovery hook called under <c>_gate</c>.</summary>
    public void RecordItemDiscoveredLocked(PlayerState player, uint itemId)
    {
        if (!player.Codex.TryDiscoverItem(itemId, _metadata.IsConsumable(itemId)))
        {
            return;
        }

        ushort newlyUnlockedTitle = player.Codex.EvaluateUnlockedTitles();
        _outbound.Pending.CodexProgresses.Add(new OutboundCodexProgress(
            player.Session.ConnectionId,
            CodexProgressKind.ItemDiscovered,
            (ushort)itemId,
            1U,
            player.Codex.UnlockedTitleMask,
            newlyUnlockedTitle));
    }

    /// <inheritdoc/>
    public ValueTask<WorldCodexOutcome> SubmitCodexActionAsync(
        ulong connectionId,
        CodexActionKind action,
        byte slotIndex,
        ushort targetId,
        CancellationToken ct = default)
    {
        _ = ct;
        WorldCodexOutcome outcome;
        bool broadcastLook = false;

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? player) || player is null)
            {
                return ValueTask.FromResult(WorldCodexOutcome.Failed(OpStatus.NotFound));
            }

            this.SeedInventoryItemsLocked(player);

            switch (action)
            {
                case CodexActionKind.Query:
                    outcome = this.BuildOutcomeLocked(player, OpStatus.Ok);
                    break;

                case CodexActionKind.EquipCosmetic:
                    OpStatus equipStatus = CodexWardrobePolicy.ValidateCosmeticEquip(player, slotIndex, targetId, _itemRules().ItemCatalog);
                    if (equipStatus == OpStatus.Ok)
                    {
                        broadcastLook = player.Codex.TrySetCosmeticSlot(slotIndex, targetId);
                    }

                    outcome = this.BuildOutcomeLocked(player, equipStatus);
                    break;

                case CodexActionKind.EquipTitle:
                    OpStatus titleStatus = CodexWardrobePolicy.ValidateTitleEquip(player, targetId);
                    if (titleStatus == OpStatus.Ok)
                    {
                        broadcastLook = player.Codex.TrySetEquippedTitle(targetId);
                    }

                    outcome = this.BuildOutcomeLocked(player, titleStatus);
                    break;

                default:
                    outcome = WorldCodexOutcome.Failed(OpStatus.Invalid);
                    break;
            }
        }

        if (broadcastLook)
        {
            _broadcastLook(connectionId);
        }

        return ValueTask.FromResult(outcome);
    }

    /// <summary>Snapshots a leaving/transferring player's codex into the transfer cache and stages persistence if dirty.</summary>
    public void OnPlayerRemovedLocked(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        CharacterCodexRecord snap = CodexBinaryCodec.Serialize(state.SourceCharacter.Id, state.Codex, DateTimeOffset.UtcNow);
        _transferCache?.Store(snap);

        if (state.Codex.IsDirty)
        {
            if (_store is not null)
            {
                _pendingLeaveRecords[state.SourceCharacter.Id] = snap;
            }

            state.Codex.IsDirty = false;
        }
    }

    /// <summary>Flushes all dirty online and pending-leave players' codex records to <see cref="ICodexStore"/>.</summary>
    public async Task FlushDirtyAsync(CancellationToken ct = default)
    {
        List<CharacterCodexRecord> dirty = [];
        List<PlayerCodexState?> states = [];
        DateTimeOffset now = DateTimeOffset.UtcNow;

        lock (_gate)
        {
            if (_pendingLeaveRecords.Count > 0)
            {
                foreach (KeyValuePair<Guid, CharacterCodexRecord> kvp in _pendingLeaveRecords)
                {
                    dirty.Add(kvp.Value);
                    states.Add(null);
                }

                _pendingLeaveRecords.Clear();
            }

            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                PlayerState player = kvp.Value;
                if (player.Codex.IsDirty)
                {
                    CharacterCodexRecord snap = CodexBinaryCodec.Serialize(player.SourceCharacter.Id, player.Codex, now);
                    _transferCache?.Store(snap);
                    dirty.Add(snap);
                    states.Add(player.Codex);
                    player.Codex.IsDirty = false;
                }
            }
        }

        if (_store is null || dirty.Count == 0)
        {
            return;
        }

        for (int i = 0; i < dirty.Count; i++)
        {
            try
            {
                await _store.UpsertAsync(dirty[i], ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                if (states[i] is { } online)
                {
                    online.IsDirty = true;
                }
                else
                {
                    lock (_gate)
                    {
                        _ = _pendingLeaveRecords.TryAdd(dirty[i].CharacterId, dirty[i]);
                    }
                }

                _logger?.LogWarning(ex, "Failed to persist codex for character {CharacterId}", dirty[i].CharacterId);
            }
        }
    }

    /// <summary>Flushes a single transferred character's dirty codex record outside the world lock (ADR-050, ADR-079).</summary>
    public async Task FlushCharacterDirtyAsync(Guid characterId, CancellationToken ct = default)
    {
        CharacterCodexRecord? toFlush = null;
        PlayerCodexState? onlineState = null;

        lock (_gate)
        {
            if (_pendingLeaveRecords.Remove(characterId, out CharacterCodexRecord? pending))
            {
                toFlush = pending;
            }
            else
            {
                foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
                {
                    if (kvp.Value.SourceCharacter.Id == characterId && kvp.Value.Codex.IsDirty)
                    {
                        toFlush = CodexBinaryCodec.Serialize(characterId, kvp.Value.Codex, DateTimeOffset.UtcNow);
                        onlineState = kvp.Value.Codex;
                        onlineState.IsDirty = false;
                        break;
                    }
                }
            }
        }

        if (toFlush is null)
        {
            return;
        }

        _transferCache?.Store(toFlush);
        if (_store is null)
        {
            return;
        }

        try
        {
            await _store.UpsertAsync(toFlush, ct).ConfigureAwait(false);
        }
        catch
        {
            lock (_gate)
            {
                if (onlineState is not null)
                {
                    onlineState.IsDirty = true;
                }
                else
                {
                    _ = _pendingLeaveRecords.TryAdd(characterId, toFlush);
                }
            }

            throw;
        }
    }

    private async Task HydratePlayerAsync(PlayerState player)
    {
        try
        {
            CharacterCodexRecord? loaded = null;
            if (_transferCache is not null && _transferCache.TryGet(player.SourceCharacter.Id, out CharacterCodexRecord? cached))
            {
                loaded = cached;
            }
            else if (_store is not null)
            {
                loaded = await _store.LoadAsync(player.SourceCharacter.Id).ConfigureAwait(false);
                if (loaded is not null)
                {
                    _transferCache?.Store(loaded);
                }
            }

            WorldCodexOutcome syncSnapshot;
            bool lookChanged = false;

            lock (_gate)
            {
                if (!_players.TryGetByConnection(player.Session.ConnectionId, out PlayerState? current) ||
                    !ReferenceEquals(current, player))
                {
                    return;
                }

                if (loaded is not null)
                {
                    uint runtimeBiomes = player.Codex.DiscoveredBiomeMask;
                    bool hadDirty = player.Codex.IsDirty;
                    CodexBinaryCodec.DeserializeInto(loaded, player.Codex, _metadata);
                    player.Codex.MergeRuntimeBiomes(runtimeBiomes);
                    this.SeedInventoryItemsLocked(player);
                    _ = player.Codex.EvaluateUnlockedTitles();
                    player.Codex.IsDirty = hadDirty || player.Codex.DiscoveredBiomeMask != loaded.DiscoveredBiomeMask;

                    lookChanged = player.Codex.CosmeticHeadId != 0 ||
                                  player.Codex.CosmeticChestId != 0 ||
                                  player.Codex.CosmeticLegsId != 0 ||
                                  player.Codex.CosmeticFeetId != 0 ||
                                  player.Codex.EquippedTitleId != 0;
                }
                else
                {
                    player.Codex.IsHydrated = true;
                }

                syncSnapshot = this.BuildOutcomeLocked(player, OpStatus.Ok);
            }

            if (lookChanged)
            {
                _broadcastLook(player.Session.ConnectionId);
            }

            _codexSink.SendCodexStatus(player.Session.ConnectionId, in syncSnapshot);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger?.LogWarning(ex, "Failed to hydrate codex for character {CharacterId}", player.SourceCharacter.Id);
        }
    }

    private void SeedInventoryItemsLocked(PlayerState player)
    {
        ReadOnlySpan<ItemSlot> slots = player.Inventory.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            uint itemId = slots[i].ItemId;
            if (itemId is > 0U and <= ushort.MaxValue)
            {
                _ = player.Codex.TryDiscoverItem(itemId, _metadata.IsConsumable(itemId));
            }
        }
    }

    private WorldCodexOutcome BuildOutcomeLocked(PlayerState player, OpStatus status)
    {
        PlayerCodexState codex = player.Codex;
        bool isCreative = player.IsCreative;
        ReadOnlySpan<uint> killsSpan = codex.KillsByArchetypeSpan;

        int killEntries = 0;
        int dropEntries = 0;
        for (int i = 0; i < killsSpan.Length; i++)
        {
            uint kills = killsSpan[i];
            if (kills > 0U)
            {
                killEntries++;
            }

            bool tier3Unlocked = isCreative ||
                                 kills >= BestiaryTier3Kills ||
                                 (_metadata.IsBoss((ushort)i) && kills >= 1U);
            if (tier3Unlocked && _metadata.GetPossibleDrops((ushort)i) is { } drops)
            {
                dropEntries += drops.Length;
            }
        }

        ushort[] archetypeIds = killEntries == 0 ? [] : new ushort[killEntries];
        uint[] killCounts = killEntries == 0 ? [] : new uint[killEntries];
        ushort[] dropOwners = dropEntries == 0 ? [] : new ushort[dropEntries];
        ushort[] dropItemIds = dropEntries == 0 ? [] : new ushort[dropEntries];

        int kIdx = 0;
        int dIdx = 0;
        for (int i = 0; i < killsSpan.Length; i++)
        {
            uint kills = killsSpan[i];
            if (kills > 0U)
            {
                archetypeIds[kIdx] = (ushort)i;
                killCounts[kIdx] = kills;
                kIdx++;
            }

            bool tier3Unlocked = isCreative ||
                                 kills >= BestiaryTier3Kills ||
                                 (_metadata.IsBoss((ushort)i) && kills >= 1U);
            if (tier3Unlocked && _metadata.GetPossibleDrops((ushort)i) is { } drops)
            {
                for (int d = 0; d < drops.Length; d++)
                {
                    dropOwners[dIdx] = (ushort)i;
                    dropItemIds[dIdx] = drops[d];
                    dIdx++;
                }
            }
        }

        ushort[] discoveredItems;
        if (codex.DiscoveredItemCount == 0)
        {
            discoveredItems = [];
        }
        else
        {
            List<ushort> itemsList = new(codex.DiscoveredItemCount);
            ReadOnlySpan<ulong> bitWords = codex.DiscoveredItemBitsSpan;
            for (int w = 0; w < bitWords.Length; w++)
            {
                ulong bits = bitWords[w];
                while (bits != 0UL)
                {
                    int bit = BitOperations.TrailingZeroCount(bits);
                    itemsList.Add((ushort)((w << 6) + bit));
                    bits &= bits - 1UL;
                }
            }

            if (codex.OverflowDiscoveredItems is { } overflow)
            {
                foreach (ushort id in overflow)
                {
                    itemsList.Add(id);
                }
            }

            discoveredItems = [.. itemsList];
        }

        return new WorldCodexOutcome(
            status,
            codex.DiscoveredBiomeMask,
            codex.UnlockedTitleMask,
            codex.CosmeticHeadId,
            codex.CosmeticChestId,
            codex.CosmeticLegsId,
            codex.CosmeticFeetId,
            codex.EquippedTitleId,
            archetypeIds,
            killCounts,
            discoveredItems,
            dropOwners,
            dropItemIds);
    }
}
