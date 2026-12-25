// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Persistence;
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
using Carbon.Contracts.Items;
using Carbon.Creatures.Definitions;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Slim application coordinator for per-character Codex tracking and <see cref="ICodexStore"/> persistence (ADR-079, SRP).
/// </summary>
internal sealed class WorldCodexCoordinator
{
    private const int BestiaryTier3Kills = 10;

    private readonly Lock _gate;
    private readonly FlushTurns _flushes = new();
    private readonly PlayerRegistry _players;
    private readonly ICodexStore? _store;
    private readonly ICodexOutboundSink _codexSink;
    private readonly OutboundTickBuffer _outbound;
    private readonly ILogger? _logger;
    private readonly CodexTransferCache? _transferCache;
    private readonly CodexCatalogMetadata _metadata = new();

    private readonly List<Task> _pendingHydrations = [];
    private readonly Dictionary<Guid, CharacterCodexRecord> _pendingLeaveRecords = new();
    private readonly CodexUnsaved _unsaved;
    private readonly TimeProvider _time;

    // Players whose codex is being read, under _gate.
    private readonly HashSet<PlayerState> _loading = [];

    /// <summary>Initializes a new instance of the <see cref="WorldCodexCoordinator"/> class.</summary>
    public WorldCodexCoordinator(
        Lock gate,
        PlayerRegistry players,
        ICodexStore? store,
        ICodexOutboundSink codexSink,
        OutboundTickBuffer outbound,
        MonsterCatalog? monsters,
        GameEconomy? economy,
        ILogger? logger,
        TimeProvider time,
        CodexTransferCache? transferCache = null)
    {
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _store = store;
        _codexSink = codexSink ?? throw new ArgumentNullException(nameof(codexSink));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _logger = logger;
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _transferCache = transferCache;
        _unsaved = transferCache?.Unsaved ?? new CodexUnsaved();

        _metadata.Rebuild(monsters, economy);
    }

    /// <summary>Gets or sets who hears a first kill, biome or item of a hydrated codex (ADR-108).</summary>
    public Action<PlayerState, AchievementDeed, uint>? Discovered { get; set; }

    /// <summary>Rebuilds precomputed monster/drop lookup tables after config reload.</summary>
    public void RebuildMetadata(MonsterCatalog? monsters, GameEconomy? economy) =>
        _metadata.Rebuild(monsters, economy);

    /// <summary>Seeds initial biome/inventory codex state for <paramref name="player"/> under <c>_gate</c>.</summary>
    public void SeedEntryStateLocked(PlayerState player, BiomeKind spawnBiome)
    {
        ArgumentNullException.ThrowIfNull(player);

        _ = player.Codex.TryDiscoverBiome(spawnBiome);
        this.SeedInventoryItemsLocked(player);
    }

    /// <summary>Starts async hydration for <paramref name="player"/> after <c>TryEnterWorld</c> releases <c>_gate</c>.</summary>
    public void StartHydration(PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(player);

        Task hydration = this.HydratePlayerAsync(player);
        lock (_pendingHydrations)
        {
            // Finished loads are let go, or the list keeps one task for every join since the start.
            _ = _pendingHydrations.RemoveAll(static task => task.IsCompleted);
            if (!hydration.IsCompleted)
            {
                _pendingHydrations.Add(hydration);
            }
        }
    }

    /// <summary>Sends the codex of a player a new connection took over (ADR-124 D6); a load under way sends it itself.</summary>
    public void ResendStatus(PlayerState player)
    {
        ulong connectionId;
        WorldCodexOutcome snapshot;
        lock (_gate)
        {
            if (!player.Codex.IsHydrated)
            {
                return;
            }

            connectionId = player.Session.ConnectionId;
            snapshot = this.BuildSnapshotLocked(player);
        }

        _codexSink.SendCodexStatus(connectionId, in snapshot);
    }

    /// <summary>Waits for all in-flight codex hydration tasks (for deterministic tests).</summary>
    internal async Task WaitForPendingHydrationsAsync()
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
        uint next = killer.Codex.RecordMonsterKill(archetypeId);
        if (next == 0U)
        {
            return;
        }

        if (next == 1U && killer.Codex.IsHydrated)
        {
            this.Discovered?.Invoke(killer, AchievementDeed.SpeciesDiscovered, archetypeId);
            if (_metadata.IsBoss(archetypeId))
            {
                this.Discovered?.Invoke(killer, AchievementDeed.BossDiscovered, archetypeId);
            }
        }

        bool justUnlockedTier3 = next == BestiaryTier3Kills || (_metadata.IsBoss(archetypeId) && next == 1U);
        ushort[] unlockedDrops = justUnlockedTier3 ? (_metadata.GetPossibleDrops(archetypeId) ?? []) : [];
        _outbound.Pending.CodexProgresses.Add(new OutboundCodexProgress(
            killer.Session.ConnectionId,
            CodexProgressKind.MonsterKill,
            archetypeId,
            next,
            unlockedDrops));
    }

    /// <summary>Zero-allocation biome discovery hook called under <c>_gate</c>.</summary>
    public void RecordBiomeLocked(PlayerState player, BiomeKind biome)
    {
        if (!player.Codex.TryDiscoverBiome(biome))
        {
            return;
        }

        if (player.Codex.IsHydrated)
        {
            this.Discovered?.Invoke(player, AchievementDeed.BiomeDiscovered, (uint)biome);
        }

        _outbound.Pending.CodexProgresses.Add(new OutboundCodexProgress(
            player.Session.ConnectionId,
            CodexProgressKind.BiomeDiscovered,
            (byte)biome,
            1U,
            []));
    }

    /// <summary>Zero-allocation item discovery hook called under <c>_gate</c>.</summary>
    public void RecordItemDiscoveredLocked(PlayerState player, uint itemId)
    {
        if (!player.Codex.TryDiscoverItem(itemId))
        {
            return;
        }

        if (player.Codex.IsHydrated)
        {
            this.Discovered?.Invoke(player, AchievementDeed.ItemDiscovered, itemId);
        }

        _outbound.Pending.CodexProgresses.Add(new OutboundCodexProgress(
            player.Session.ConnectionId,
            CodexProgressKind.ItemDiscovered,
            (ushort)itemId,
            1U,
            []));
    }

    /// <summary>Zero-allocation scan of the player's inventory slots called under <c>_gate</c> whenever inventory mutates.</summary>
    public void RecordInventoryItemsLocked(PlayerState player)
    {
        ReadOnlySpan<ItemSlot> slots = player.Inventory.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            uint itemId = slots[i].ItemId;
            if (itemId is > 0U and <= ushort.MaxValue)
            {
                this.RecordItemDiscoveredLocked(player, itemId);
            }
        }
    }

    /// <summary>Stages a full Codex status refresh for dispatch after <c>_gate</c> is released (e.g. on Creative Mode toggle).</summary>
    public void QueueStatusSyncLocked(PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(player);
        _outbound.Pending.CodexStatuses.Add((player.Session.ConnectionId, this.BuildSnapshotLocked(player)));
    }

    /// <summary>Snapshots a leaving/transferring player's codex into the transfer cache and stages persistence if dirty.</summary>
    public void OnPlayerRemovedLocked(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        CharacterCodexRecord snap = CodexBinaryCodec.Serialize(state.SourceCharacter.Id, state.Codex, _time.GetUtcNow());

        // A codex never read holds this visit alone: it is added to the stored one, never written or handed over as it.
        if (!state.Codex.IsHydrated)
        {
            if (_store is not null)
            {
                _unsaved.Add(snap);
            }

            state.Codex.IsDirty = false;
            return;
        }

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
    public Task FlushDirtyAsync(CancellationToken ct = default) => _flushes.RunAsync(this.FlushAllAsync, ct);

    // A whole row is written each time, so two flushes side by side could leave the older one: one at a time.
    private async Task FlushAllAsync(CancellationToken ct)
    {
        await this.RetryLoadsAsync(ct).ConfigureAwait(false);
        await this.WriteUnsavedAsync(ct).ConfigureAwait(false);

        List<CharacterCodexRecord> dirty = [];
        List<PlayerCodexState?> states = [];
        DateTimeOffset now = _time.GetUtcNow();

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
                if (player.Codex.IsDirty && player.Codex.IsHydrated)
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
                lock (_gate)
                {
                    this.RequeueLocked(dirty[i], states[i]);
                }

                _logger?.LogWarning(ex, "Failed to persist codex for character {CharacterId}", dirty[i].CharacterId);
            }
        }
    }

    // A load that failed is repeated, and awaited so the last flush of a shutdown still adds this visit.
    private async Task RetryLoadsAsync(CancellationToken ct)
    {
        List<PlayerState> unread = [];
        lock (_gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                if (!kvp.Value.Codex.IsHydrated && !_loading.Contains(kvp.Value))
                {
                    unread.Add(kvp.Value);
                }
            }
        }

        foreach (PlayerState player in unread)
        {
            ct.ThrowIfCancellationRequested();

            // A store that does not answer is asked once per flush, not once per player.
            if (!await this.HydratePlayerAsync(player, ct).ConfigureAwait(false))
            {
                return;
            }
        }
    }

    // Visits that ended before their codex was read: read it now and add them. A character online here takes them when
    // its own load succeeds.
    private async Task WriteUnsavedAsync(CancellationToken ct)
    {
        if (_store is null)
        {
            return;
        }

        List<CharacterCodexRecord> visits;
        lock (_gate)
        {
            HashSet<Guid> online = [];
            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                _ = online.Add(kvp.Value.SourceCharacter.Id);
            }

            visits = _unsaved.BeginWrites(id => !online.Contains(id));
        }

        foreach (CharacterCodexRecord visit in visits)
        {
            bool written = false;
            try
            {
                CharacterCodexRecord? stored = await _store.LoadAsync(visit.CharacterId, ct).ConfigureAwait(false);
                CharacterCodexRecord whole = stored is null ? visit : CodexUnsaved.Sum(stored, visit);
                await _store.UpsertAsync(whole, ct).ConfigureAwait(false);
                _transferCache?.Store(whole);
                written = true;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger?.LogWarning(ex, "Failed to persist codex for character {CharacterId}", visit.CharacterId);
            }
            finally
            {
                _unsaved.EndWrite(visit, written);
            }

            if (!written)
            {
                // The other visits stay waiting for the next flush.
                foreach (CharacterCodexRecord waiting in visits.GetRange(visits.IndexOf(visit) + 1, visits.Count - visits.IndexOf(visit) - 1))
                {
                    _unsaved.EndWrite(waiting, written: false);
                }

                return;
            }
        }
    }

    /// <summary>Flushes a single transferred character's dirty codex record outside the world lock (ADR-050, ADR-079).</summary>
    public Task FlushCharacterDirtyAsync(Guid characterId, CancellationToken ct = default) =>
        _flushes.RunAsync(token => this.FlushOneAsync(characterId, token), ct);

    // A player who left while the write ran has no live state to mark: the record waits with the other leavers.
    private void RequeueLocked(CharacterCodexRecord record, PlayerCodexState? online)
    {
        if (online is not null)
        {
            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                if (ReferenceEquals(kvp.Value.Codex, online))
                {
                    online.IsDirty = true;
                    return;
                }
            }
        }

        _ = _pendingLeaveRecords.TryAdd(record.CharacterId, record);
    }

    private async Task FlushOneAsync(Guid characterId, CancellationToken ct)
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
                    if (kvp.Value.SourceCharacter.Id == characterId && kvp.Value.Codex.IsDirty && kvp.Value.Codex.IsHydrated)
                    {
                        toFlush = CodexBinaryCodec.Serialize(characterId, kvp.Value.Codex, _time.GetUtcNow());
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
                this.RequeueLocked(toFlush, onlineState);
            }

            throw;
        }
    }

    private async Task<bool> HydratePlayerAsync(PlayerState player, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _ = _loading.Add(player);
        }

        try
        {
            int version = _unsaved.Version(player.SourceCharacter.Id);
            CharacterCodexRecord? loaded = null;
            if (_transferCache is not null && _transferCache.TryGet(player.SourceCharacter.Id, out CharacterCodexRecord? cached))
            {
                loaded = cached;
            }
            else if (_store is not null)
            {
                loaded = await _store.LoadAsync(player.SourceCharacter.Id, ct).ConfigureAwait(false);
                if (loaded is not null)
                {
                    _transferCache?.Store(loaded);
                }
            }

            WorldCodexOutcome syncSnapshot;

            lock (_gate)
            {
                if (!_players.TryGetByConnection(player.Session.ConnectionId, out PlayerState? current) ||
                    !ReferenceEquals(current, player))
                {
                    return true;
                }

                if (player.Codex.IsHydrated || !_unsaved.TryTake(player.SourceCharacter.Id, version, out CharacterCodexRecord? earlier))
                {
                    return true;
                }

                if (loaded is not null)
                {
                    // What was found and killed while the codex was being read is added to it.
                    CharacterCodexRecord visit = CodexBinaryCodec.Serialize(player.SourceCharacter.Id, player.Codex, loaded.UpdatedAtUtc);
                    bool hadDirty = player.Codex.IsDirty;
                    CodexBinaryCodec.DeserializeInto(loaded, player.Codex);
                    if (earlier is not null)
                    {
                        CodexBinaryCodec.Add(earlier, player.Codex);
                    }

                    CodexBinaryCodec.Add(visit, player.Codex);
                    this.SeedInventoryItemsLocked(player);
                    player.Codex.IsDirty = hadDirty || earlier is not null || player.Codex.DiscoveredBiomeMask != loaded.DiscoveredBiomeMask;
                    this.ReportEntryDiscoveriesLocked(player, loaded.DiscoveredBiomeMask, loaded);
                }
                else
                {
                    if (earlier is not null)
                    {
                        CodexBinaryCodec.Add(earlier, player.Codex);
                        player.Codex.IsDirty = true;
                    }

                    player.Codex.IsHydrated = true;
                    this.ReportEntryDiscoveriesLocked(player, 0U, null);
                }

                syncSnapshot = this.BuildSnapshotLocked(player);
            }

            _codexSink.SendCodexStatus(player.Session.ConnectionId, in syncSnapshot);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger?.LogWarning(ex, "Failed to hydrate codex for character {CharacterId}", player.SourceCharacter.Id);
            return false;
        }
        finally
        {
            lock (_gate)
            {
                _ = _loading.Remove(player);
            }
        }

        return true;
    }

    // What entering found (the spawn biome, carried items) is discovered before the codex is read, so it is reported here.
    private void ReportEntryDiscoveriesLocked(PlayerState player, uint savedBiomes, CharacterCodexRecord? saved)
    {
        if (this.Discovered is not { } discovered)
        {
            return;
        }

        uint biomes = player.Codex.DiscoveredBiomeMask & ~savedBiomes;
        for (int bit = 0; biomes != 0U; bit++, biomes >>= 1)
        {
            if ((biomes & 1U) != 0U)
            {
                discovered(player, AchievementDeed.BiomeDiscovered, (uint)bit);
            }
        }

        PlayerCodexState before = new();
        if (saved is not null)
        {
            CodexBinaryCodec.DeserializeInto(saved, before);
        }

        ReadOnlySpan<ItemSlot> slots = player.Inventory.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            uint itemId = slots[i].ItemId;
            if (itemId is > 0U and <= ushort.MaxValue && before.TryDiscoverItem(itemId))
            {
                discovered(player, AchievementDeed.ItemDiscovered, itemId);
            }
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
                _ = player.Codex.TryDiscoverItem(itemId);
            }
        }
    }

    private WorldCodexOutcome BuildSnapshotLocked(PlayerState player)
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
            codex.DiscoveredBiomeMask,
            archetypeIds,
            killCounts,
            discoveredItems,
            dropOwners,
            dropItemIds);
    }
}
