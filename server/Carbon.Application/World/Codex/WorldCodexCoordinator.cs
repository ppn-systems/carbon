// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Codex;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Creatures.Definitions;
using Carbon.Economy;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Authoritative coordinator for per-character Codex tracking, title milestone evaluation,
/// Cosmetic Wardrobe validation, and <see cref="ICodexStore"/> persistence (ADR-079).
/// </summary>
internal sealed class WorldCodexCoordinator : IWorldCodexService
{
    private const int BestiaryTier3Kills = 10;

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly ICodexStore? _store;
    private readonly IPlayerStateSink _playerSink;
    private readonly Func<ItemRules> _itemRules;
    private readonly Action<ulong> _broadcastLook;
    private readonly ILogger? _logger;
    private readonly ConcurrentDictionary<Guid, CharacterCodexRecord>? _sharedCache;

    private readonly bool[] _isBossByArchetype = new bool[PlayerCodexState.MaxArchetypes];
    private readonly bool[] _isCavernByArchetype = new bool[PlayerCodexState.MaxArchetypes];
    private readonly byte[] _bossBitByArchetype = new byte[PlayerCodexState.MaxArchetypes];
    private readonly ushort[]?[] _possibleDropsByArchetype = new ushort[PlayerCodexState.MaxArchetypes][];
    private readonly bool[] _isConsumableByItem = new bool[PlayerCodexState.MaxBitsetItems];

    private readonly List<Task> _pendingHydrations = [];
    private readonly Dictionary<Guid, CharacterCodexRecord> _pendingLeaveRecords = new();

    /// <summary>Initializes a new instance of the <see cref="WorldCodexCoordinator"/> class.</summary>
    public WorldCodexCoordinator(
        Lock gate,
        PlayerRegistry players,
        ICodexStore? store,
        IPlayerStateSink playerSink,
        Func<ItemRules> itemRules,
        MonsterCatalog? monsters,
        GameEconomy? economy,
        Action<ulong> broadcastLook,
        ILogger? logger,
        ConcurrentDictionary<Guid, CharacterCodexRecord>? sharedCache = null)
    {
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _store = store;
        _playerSink = playerSink ?? throw new ArgumentNullException(nameof(playerSink));
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _broadcastLook = broadcastLook ?? throw new ArgumentNullException(nameof(broadcastLook));
        _logger = logger;
        _sharedCache = sharedCache;

        this.RebuildMetadataTables(monsters, economy, _itemRules().ItemCatalog);
    }

    /// <summary>Rebuilds precomputed monster/item/drop lookup tables after config reload.</summary>
    public void RebuildMetadataTables(MonsterCatalog? monsters, GameEconomy? economy, ItemCatalog? items)
    {
        Array.Clear(_isBossByArchetype);
        Array.Clear(_isCavernByArchetype);
        Array.Clear(_bossBitByArchetype);
        Array.Clear(_possibleDropsByArchetype);
        Array.Clear(_isConsumableByItem);

        if (items is not null)
        {
            ReadOnlySpan<ItemCatalogEntry> allItems = items.All;
            for (int i = 0; i < allItems.Length; i++)
            {
                ItemCatalogEntry entry = allItems[i];
                if (entry.Id < PlayerCodexState.MaxBitsetItems && entry.Category == ItemCategory.Consumable)
                {
                    _isConsumableByItem[entry.Id] = true;
                }
            }
        }

        if (monsters is null)
        {
            return;
        }

        byte nextBossBit = 0;
        ReadOnlySpan<MonsterDefinition> defs = monsters.Definitions;
        for (int i = 0; i < defs.Length; i++)
        {
            MonsterDefinition def = defs[i];
            if (def.ArchetypeId == 0 || def.ArchetypeId >= PlayerCodexState.MaxArchetypes)
            {
                continue;
            }

            if (def.IsBoss)
            {
                if (!_isBossByArchetype[def.ArchetypeId] && nextBossBit < 31)
                {
                    _bossBitByArchetype[def.ArchetypeId] = nextBossBit++;
                }

                _isBossByArchetype[def.ArchetypeId] = true;
            }

            for (int b = 0; b < def.PreferredBiomes.Count; b++)
            {
                if (def.PreferredBiomes[b] == BiomeKind.Cavern)
                {
                    _isCavernByArchetype[def.ArchetypeId] = true;
                    break;
                }
            }

            if (economy is not null && !string.IsNullOrWhiteSpace(def.LootTableId) &&
                economy.Loot.TryGet(def.LootTableId, out LootTable? table) && table is not null)
            {
                HashSet<ushort> distinctDrops = [];
                ReadOnlySpan<LootEntry> guaranteed = table.Guaranteed;
                for (int g = 0; g < guaranteed.Length; g++)
                {
                    if (guaranteed[g].ItemId is > 0U and <= ushort.MaxValue)
                    {
                        _ = distinctDrops.Add((ushort)guaranteed[g].ItemId);
                    }
                }

                ReadOnlySpan<LootEntry> weighted = table.Weighted;
                for (int w = 0; w < weighted.Length; w++)
                {
                    if (weighted[w].ItemId is > 0U and <= ushort.MaxValue)
                    {
                        _ = distinctDrops.Add((ushort)weighted[w].ItemId);
                    }
                }

                if (distinctDrops.Count > 0)
                {
                    ushort[] sorted = new ushort[distinctDrops.Count];
                    distinctDrops.CopyTo(sorted);
                    Array.Sort(sorted);
                    _possibleDropsByArchetype[def.ArchetypeId] = sorted;
                }
            }
        }
    }

    /// <summary>Starts async hydration for <paramref name="player"/> when entering the world.</summary>
    public void OnPlayerEntered(PlayerState player, BiomeKind spawnBiome)
    {
        ArgumentNullException.ThrowIfNull(player);

        // Seed starting biome and any items currently in inventory/equipment.
        this.SeedInventoryAndBiomeLocked(player, spawnBiome);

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
        if (archetypeId == 0 || archetypeId >= PlayerCodexState.MaxArchetypes)
        {
            return;
        }

        PlayerCodexState codex = killer.Codex;
        uint previous = codex.KillsByArchetype[archetypeId];
        uint next = previous == uint.MaxValue ? uint.MaxValue : previous + 1U;
        codex.KillsByArchetype[archetypeId] = next;
        if (previous == 0U)
        {
            codex.DistinctMonstersKilled++;
        }

        codex.TotalMonsterKills++;
        if (_isCavernByArchetype[archetypeId])
        {
            codex.CavernMonsterKills++;
        }

        if (_isBossByArchetype[archetypeId])
        {
            codex.BossesKilledMask |= 1u << _bossBitByArchetype[archetypeId];
        }

        ushort newlyUnlockedTitle = CodexTitleEvaluator.Evaluate(codex);
        codex.IsDirty = true;

        _playerSink.SendCodexProgress(
            killer.Session.ConnectionId,
            CodexProgressKind.MonsterKill,
            archetypeId,
            next,
            codex.UnlockedTitleMask,
            newlyUnlockedTitle);
    }

    /// <summary>Zero-allocation biome discovery hook called under <c>_gate</c>.</summary>
    public void RecordBiomeLocked(PlayerState player, BiomeKind biome)
    {
        byte idx = (byte)biome;
        if (idx >= 32)
        {
            return;
        }

        uint bit = 1u << idx;
        PlayerCodexState codex = player.Codex;
        if ((codex.DiscoveredBiomeMask & bit) != 0U)
        {
            return;
        }

        codex.DiscoveredBiomeMask |= bit;
        ushort newlyUnlockedTitle = CodexTitleEvaluator.Evaluate(codex);
        codex.IsDirty = true;

        _playerSink.SendCodexProgress(
            player.Session.ConnectionId,
            CodexProgressKind.BiomeDiscovered,
            idx,
            1U,
            codex.UnlockedTitleMask,
            newlyUnlockedTitle);
    }

    /// <summary>Zero-allocation item discovery hook called under <c>_gate</c>.</summary>
    public void RecordItemDiscoveredLocked(PlayerState player, uint itemId)
    {
        if (itemId == 0U || itemId > ushort.MaxValue)
        {
            return;
        }

        PlayerCodexState codex = player.Codex;
        bool isConsumable = itemId < _isConsumableByItem.Length && _isConsumableByItem[itemId];
        if (!codex.TryMarkItemDiscovered(itemId, isConsumable))
        {
            return;
        }

        ushort newlyUnlockedTitle = CodexTitleEvaluator.Evaluate(codex);
        codex.IsDirty = true;

        _playerSink.SendCodexProgress(
            player.Session.ConnectionId,
            CodexProgressKind.ItemDiscovered,
            (ushort)itemId,
            1U,
            codex.UnlockedTitleMask,
            newlyUnlockedTitle);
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

            // Ensure any items currently in bag/equipment are recorded as discovered.
            this.SeedInventoryItemsLocked(player);

            switch (action)
            {
                case CodexActionKind.Query:
                    outcome = this.BuildOutcomeLocked(player, OpStatus.Ok);
                    break;

                case CodexActionKind.EquipCosmetic:
                    OpStatus equipStatus = this.TryApplyCosmeticSlotLocked(player, slotIndex, targetId, out broadcastLook);
                    outcome = this.BuildOutcomeLocked(player, equipStatus);
                    break;

                case CodexActionKind.EquipTitle:
                    OpStatus titleStatus = this.TryApplyTitleLocked(player, targetId, out broadcastLook);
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

    /// <summary>Snapshots a leaving/transferring player's codex into the shared cache and stages persistence if dirty.</summary>
    public void OnPlayerRemovedLocked(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        CharacterCodexRecord snap = state.Codex.ToRecord(state.SourceCharacter.Id, DateTimeOffset.UtcNow);
        _sharedCache?[state.SourceCharacter.Id] = snap;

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
                    CharacterCodexRecord snap = player.Codex.ToRecord(player.SourceCharacter.Id, now);
                    _sharedCache?[player.SourceCharacter.Id] = snap;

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
                        toFlush = kvp.Value.Codex.ToRecord(characterId, DateTimeOffset.UtcNow);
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

        _sharedCache?[characterId] = toFlush;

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
            if (_sharedCache is not null && _sharedCache.TryGetValue(player.SourceCharacter.Id, out CharacterCodexRecord? cached))
            {
                loaded = cached;
            }
            else if (_store is not null)
            {
                loaded = await _store.LoadAsync(player.SourceCharacter.Id).ConfigureAwait(false);
                if (loaded is not null && _sharedCache is not null)
                {
                    _sharedCache[player.SourceCharacter.Id] = loaded;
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
                    player.Codex.ApplyRecord(loaded, _isBossByArchetype, _isCavernByArchetype, _bossBitByArchetype, _isConsumableByItem);
                    player.Codex.DiscoveredBiomeMask |= runtimeBiomes;
                    this.SeedInventoryItemsLocked(player);
                    _ = CodexTitleEvaluator.Evaluate(player.Codex);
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

            _playerSink.SendCodexStatus(player.Session.ConnectionId, in syncSnapshot);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger?.LogWarning(ex, "Failed to hydrate codex for character {CharacterId}", player.SourceCharacter.Id);
        }
    }

    private void SeedInventoryAndBiomeLocked(PlayerState player, BiomeKind spawnBiome)
    {
        byte biomeIdx = (byte)spawnBiome;
        if (biomeIdx < 32)
        {
            player.Codex.DiscoveredBiomeMask |= 1u << biomeIdx;
        }

        this.SeedInventoryItemsLocked(player);
        _ = CodexTitleEvaluator.Evaluate(player.Codex);
    }

    private void SeedInventoryItemsLocked(PlayerState player)
    {
        ReadOnlySpan<ItemSlot> slots = player.Inventory.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            uint itemId = slots[i].ItemId;
            if (itemId == 0U || itemId > ushort.MaxValue)
            {
                continue;
            }

            bool isConsumable = itemId < _isConsumableByItem.Length && _isConsumableByItem[itemId];
            if (player.Codex.TryMarkItemDiscovered(itemId, isConsumable))
            {
                player.Codex.IsDirty = true;
            }
        }
    }

    private OpStatus TryApplyCosmeticSlotLocked(PlayerState player, byte slotIndex, ushort targetId, out bool changed)
    {
        changed = false;
        if (slotIndex >= CosmeticSlotIds.SlotCount)
        {
            return OpStatus.Invalid;
        }

        if (targetId != CosmeticSlotIds.None && targetId != CosmeticSlotIds.Hidden)
        {
            EquipmentSlotKind expectedSlot = slotIndex switch
            {
                CosmeticSlotIds.HeadSlotIndex => EquipmentSlotKind.Head,
                CosmeticSlotIds.ChestSlotIndex => EquipmentSlotKind.Chest,
                CosmeticSlotIds.LegsSlotIndex => EquipmentSlotKind.Legs,
                CosmeticSlotIds.FeetSlotIndex => EquipmentSlotKind.Feet,
                _ => EquipmentSlotKind.None,
            };

            if (!_itemRules().ItemCatalog.TryGet(targetId, out ItemCatalogEntry? item) ||
                item is null ||
                item.EquipSlot != expectedSlot)
            {
                return OpStatus.Invalid;
            }

            if (!player.IsCreative && !player.Codex.HasDiscoveredItem(targetId))
            {
                return OpStatus.Forbidden;
            }
        }

        if (player.Codex.GetCosmeticSlot(slotIndex) == targetId)
        {
            return OpStatus.Ok;
        }

        player.Codex.SetCosmeticSlot(slotIndex, targetId);
        player.Codex.IsDirty = true;
        changed = true;
        return OpStatus.Ok;
    }

    private OpStatus TryApplyTitleLocked(PlayerState player, ushort titleId, out bool changed)
    {
        changed = false;
        if (titleId != 0)
        {
            if (titleId > CodexTitleEvaluator.TitleCount)
            {
                return OpStatus.Invalid;
            }

            if (!player.IsCreative && !player.Codex.HasUnlockedTitle(titleId))
            {
                return OpStatus.Forbidden;
            }
        }

        if (player.Codex.EquippedTitleId == titleId)
        {
            return OpStatus.Ok;
        }

        player.Codex.EquippedTitleId = titleId;
        player.Codex.IsDirty = true;
        changed = true;
        return OpStatus.Ok;
    }

    private WorldCodexOutcome BuildOutcomeLocked(PlayerState player, OpStatus status)
    {
        PlayerCodexState codex = player.Codex;
        bool isCreative = player.IsCreative;

        int killEntries = 0;
        int dropEntries = 0;
        for (int i = 0; i < codex.KillsByArchetype.Length; i++)
        {
            uint kills = codex.KillsByArchetype[i];
            if (kills > 0U)
            {
                killEntries++;
            }

            bool tier3Unlocked = isCreative ||
                                 kills >= BestiaryTier3Kills ||
                                 (_isBossByArchetype[i] && kills >= 1U);
            if (tier3Unlocked && _possibleDropsByArchetype[i] is { } drops)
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
        for (int i = 0; i < codex.KillsByArchetype.Length; i++)
        {
            uint kills = codex.KillsByArchetype[i];
            if (kills > 0U)
            {
                archetypeIds[kIdx] = (ushort)i;
                killCounts[kIdx] = kills;
                kIdx++;
            }

            bool tier3Unlocked = isCreative ||
                                 kills >= BestiaryTier3Kills ||
                                 (_isBossByArchetype[i] && kills >= 1U);
            if (tier3Unlocked && _possibleDropsByArchetype[i] is { } drops)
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
            for (int w = 0; w < codex.DiscoveredItemBits.Length; w++)
            {
                ulong bits = codex.DiscoveredItemBits[w];
                while (bits != 0UL)
                {
                    int bit = System.Numerics.BitOperations.TrailingZeroCount(bits);
                    itemsList.Add((ushort)((w << 6) + bit));
                    bits &= bits - 1UL;
                }
            }

            if (codex.OverflowDiscoveredItems is not null)
            {
                foreach (ushort id in codex.OverflowDiscoveredItems)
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
