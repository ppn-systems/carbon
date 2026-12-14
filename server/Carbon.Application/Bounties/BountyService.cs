// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Primitives.Random;

namespace Carbon.Application.Bounties;

/// <summary>
/// Server-authoritative daily bounty board service (ADR-077).
/// Generates 4 deterministic daily contracts per world day using <see cref="IGameplayEntropy"/> and persists
/// per-character progress via <see cref="IBountyStore"/>.
/// </summary>
public sealed class BountyService
{
    /// <summary>Number of contract rank slots offered on the daily bounty board.</summary>
    public const int DailySlotCount = BountyTierCatalog.TierCount;

    /// <summary>Maximum number of bounty contracts a character may accept per world day.</summary>
    public const byte MaxDailyTurns = BountyTierCatalog.MaxDailyTurns;

    /// <summary>Sentinel slot index storing daily turns consumed in <c>character_bounties</c>.</summary>
    public const byte DailyTurnsMetaSlot = 255;

    private const ulong BountyDomainTag = 0x59544E4F425F4B47UL; // "GK_BONTY"

    private sealed record DailyContractCache(int DayNumber, BountyBoardPolicy Policy, BountyContractTemplate[] Templates);

    private readonly IGameplayEntropy _entropy;
    private readonly IBountyStore _store;
    private volatile BountyBoardPolicy _policy;
    private DailyContractCache? _dailyCache;

    /// <summary>Initializes a new instance of the <see cref="BountyService"/> class.</summary>
    /// <param name="entropy">Server-secret gameplay entropy source (ADR-026).</param>
    /// <param name="store">Persistent per-character bounty progress store.</param>
    /// <param name="policy">Optional catalog-driven target and reward ID policy.</param>
    public BountyService(IGameplayEntropy entropy, IBountyStore store, BountyBoardPolicy? policy = null)
    {
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _policy = policy ?? BountyBoardPolicy.Default;
    }

    /// <summary>Gets the underlying persistence store.</summary>
    internal IBountyStore Store => _store;

    /// <summary>Replaces the active bounty board policy (for example on config hot-reload).</summary>
    public void UpdatePolicy(BountyBoardPolicy policy) =>
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));

    /// <summary>
    /// Deterministically generates (or returns cached) the 4 daily bounty contracts for <paramref name="dayNumber"/>
    /// as a zero-allocation span.
    /// </summary>
    /// <param name="dayNumber">Current world day number.</param>
    /// <returns>The 4 daily contract templates in slot order (<c>0..3</c>).</returns>
    public ReadOnlySpan<BountyContractTemplate> GetDailyContractsSpan(int dayNumber) =>
        this.GetOrCreateDailyContractsArray(dayNumber);

    /// <summary>
    /// Deterministically generates (or returns cached) the 4 daily bounty contracts for <paramref name="dayNumber"/>.
    /// </summary>
    /// <param name="dayNumber">Current world day number.</param>
    /// <returns>The 4 daily contract templates in slot order (<c>0..3</c>).</returns>
    public IReadOnlyList<BountyContractTemplate> GetDailyContracts(int dayNumber) =>
        this.GetOrCreateDailyContractsArray(dayNumber);

    /// <summary>
    /// Deterministically fills the 8 tiered bounty contracts for (<paramref name="characterId"/>, <paramref name="dayNumber"/>, turn 1)
    /// into <paramref name="destination"/> with zero heap allocations.
    /// </summary>
    public void FillCharacterContracts(Guid characterId, int dayNumber, Span<BountyContractTemplate> destination) =>
        this.FillCharacterContracts(characterId, dayNumber, turnNumber: 1, destination);

    /// <summary>
    /// Deterministically fills the 8 tiered bounty contracts for (<paramref name="characterId"/>, <paramref name="dayNumber"/>, <paramref name="turnNumber"/>)
    /// into <paramref name="destination"/> with zero heap allocations.
    /// </summary>
    public void FillCharacterContracts(Guid characterId, int dayNumber, int turnNumber, Span<BountyContractTemplate> destination)
    {
        if (destination.Length < DailySlotCount)
        {
            throw new ArgumentException($"Destination must hold at least {DailySlotCount} contracts.", nameof(destination));
        }

        ulong charLo = 0UL;
        ulong charHi = 0UL;
        if (characterId != Guid.Empty)
        {
            Span<byte> guidBytes = stackalloc byte[16];
            _ = characterId.TryWriteBytes(guidBytes);
            charLo = BinaryPrimitives.ReadUInt64LittleEndian(guidBytes);
            charHi = BinaryPrimitives.ReadUInt64LittleEndian(guidBytes[8..]);
        }

        ulong dayKey = dayNumber < 0 ? 0UL : (ulong)dayNumber;
        ulong turnKey = (ulong)Math.Max(1, turnNumber) * 0x9E3779B97F4A7C15UL;
        ulong domainKey = BountyDomainTag ^ charLo ^ (charHi << 1) ^ turnKey;
        ulong characterKey = dayKey ^ charHi ^ (charLo >> 17) ^ (turnKey >> 11);
        DeterministicRandom rng = _entropy.KeyAt(dayKey).CreateRandom(domainKey, characterKey);
        BountyBoardPolicy policy = _policy;

        for (int slot = 0; slot < DailySlotCount; slot++)
        {
            BountyTierSpec spec = BountyTierCatalog.ForSlot(slot);
            ImmutableArray<ushort> pool = policy.GetTargetsForTier(spec.Tier);
            ushort targetId = pool[rng.NextInt(0, pool.Length)];
            ushort reqCount = (ushort)rng.NextInt(spec.MinCount, spec.MaxCount + 1);

            int roll = rng.NextInt(0, 100);
            int rolledGold = 0;
            int rolledDiamonds = 0;
            ushort rewardItem = 0;
            ushort rewardItemCount = 0;

            if (roll < spec.TicketChancePercent)
            {
                rewardItem = policy.LuckyTicketItemId;
                rewardItemCount = (ushort)rng.NextInt(spec.MinTickets, spec.MaxTickets + 1);
            }
            else if (roll < spec.TicketChancePercent + spec.DiamondChancePercent)
            {
                rolledDiamonds = rng.NextInt(spec.MinDiamonds, spec.MaxDiamonds + 1);
            }
            else
            {
                rolledGold = rng.NextInt(spec.MinGold, spec.MaxGold + 1);
            }

            destination[slot] = new BountyContractTemplate(
                spec.ObjectiveKind,
                targetId,
                reqCount,
                rolledGold,
                RewardPotential: 0UL,
                rewardItem,
                rewardItemCount,
                rolledDiamonds);
        }
    }

    /// <summary>Generates the 8 tiered bounty contracts for (<paramref name="characterId"/>, <paramref name="dayNumber"/>, <paramref name="turnNumber"/>).</summary>
    public BountyContractTemplate[] GetCharacterContracts(Guid characterId, int dayNumber, int turnNumber = 1)
    {
        BountyContractTemplate[] templates = new BountyContractTemplate[DailySlotCount];
        this.FillCharacterContracts(characterId, dayNumber, turnNumber, templates);
        return templates;
    }

    /// <summary>Extracts the number of daily bounty turns consumed from <paramref name="records"/>.</summary>
    public static byte ExtractDailyTurnsUsed(IReadOnlyList<BountyProgressRecord?> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        BountyProgressRecord? meta = FindSlot(records, DailyTurnsMetaSlot);
        return meta is null ? (byte)0 : (byte)Math.Min(byte.MaxValue, (int)meta.Progress);
    }

    /// <summary>Returns <see langword="true"/> if any board slot (<c>0..7</c>) is currently <see cref="BountySlotState.Accepted"/> or <see cref="BountySlotState.Completed"/>.</summary>
    public static bool HasActiveContract(IReadOnlyList<BountyProgressRecord?> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        for (int i = 0; i < records.Count; i++)
        {
            BountyProgressRecord? r = records[i];
            if (r is not null &&
                r.SlotIndex < DailySlotCount &&
                r.State is BountySlotState.Accepted or BountySlotState.Completed)
            {
                return true;
            }
        }

        return false;
    }

    private BountyContractTemplate[] GetOrCreateDailyContractsArray(int dayNumber)
    {
        BountyBoardPolicy policy = _policy;
        DailyContractCache? cached = Volatile.Read(ref _dailyCache);
        if (cached is not null && cached.DayNumber == dayNumber && ReferenceEquals(cached.Policy, policy))
        {
            return cached.Templates;
        }

        BountyContractTemplate[] templates = this.GetCharacterContracts(Guid.Empty, dayNumber);
        Volatile.Write(ref _dailyCache, new DailyContractCache(dayNumber, policy, templates));
        return templates;
    }

    /// <summary>Projects wire-ready daily bounty entries from persisted or in-memory slot records.</summary>
    public BountyContractEntry[] ProjectEntries(
        int dayNumber,
        IReadOnlyList<BountyProgressRecord?> records,
        Func<ushort, int>? countAvailableItems = null)
    {
        ArgumentNullException.ThrowIfNull(records);
        ReadOnlySpan<BountyContractTemplate> templates = this.GetDailyContractsSpan(dayNumber);
        return BuildEntries(
            templates,
            records,
            countAvailableItems,
            countAvailableItems is null ? null : static (fn, id) => fn!(id));
    }

    /// <summary>
    /// Projects wire-ready daily bounty entries from persisted or in-memory slot records using a caller-supplied
    /// <paramref name="state"/> to avoid closure allocations.
    /// </summary>
    public BountyContractEntry[] ProjectEntries<TState>(
        int dayNumber,
        IReadOnlyList<BountyProgressRecord?> records,
        TState state,
        Func<TState, ushort, int>? countAvailableItems)
    {
        ArgumentNullException.ThrowIfNull(records);
        ReadOnlySpan<BountyContractTemplate> templates = this.GetDailyContractsSpan(dayNumber);
        return BuildEntries(templates, records, state, countAvailableItems);
    }

    /// <summary>Loads the character's current daily bounty board entries.</summary>
    public async Task<BountyContractEntry[]> QueryAsync(
        Guid characterId,
        int dayNumber,
        Func<ushort, int>? countAvailableItems = null,
        CancellationToken ct = default)
    {
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        byte turnsUsed = ExtractDailyTurnsUsed(records);
        BountyContractTemplate[] templates = this.GetCharacterContracts(characterId, dayNumber, Math.Max(1, (int)turnsUsed));
        return BuildEntries(templates, records, countAvailableItems);
    }

    /// <summary>Loads the character's current daily bounty board entries along with consumed daily turns.</summary>
    public async Task<(BountyContractEntry[] Entries, byte DailyTurnsUsed)> QueryWithTurnsAsync(
        Guid characterId,
        int dayNumber,
        Func<ushort, int>? countAvailableItems = null,
        CancellationToken ct = default)
    {
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        byte turnsUsed = ExtractDailyTurnsUsed(records);
        BountyContractTemplate[] templates = this.GetCharacterContracts(characterId, dayNumber, Math.Max(1, (int)turnsUsed));
        return (BuildEntries(templates, records, countAvailableItems), turnsUsed);
    }

    /// <summary>Accepts an available daily bounty contract slot (enforcing 1 active contract and 10 daily turns).</summary>
    public async Task<(OpStatus Status, BountyContractEntry[] Entries)> AcceptAsync(
        Guid characterId,
        int dayNumber,
        byte slotIndex,
        Func<ushort, int>? countAvailableItems = null,
        CancellationToken ct = default)
    {
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        byte turnsUsed = ExtractDailyTurnsUsed(records);
        BountyContractTemplate[] currentTemplates = this.GetCharacterContracts(characterId, dayNumber, Math.Max(1, (int)turnsUsed));
        if (slotIndex >= DailySlotCount)
        {
            return (OpStatus.Invalid, BuildEntries(currentTemplates, records, countAvailableItems));
        }

        BountyProgressRecord? existing = FindSlot(records, slotIndex);
        if (HasActiveContract(records) ||
            turnsUsed >= MaxDailyTurns ||
            (existing is not null && existing.State != BountySlotState.Available))
        {
            return (OpStatus.Conflict, BuildEntries(currentTemplates, records, countAvailableItems));
        }

        byte nextTurns = (byte)(turnsUsed + 1);
        BountyProgressRecord meta = new(characterId, dayNumber, DailyTurnsMetaSlot, BountySlotState.Available, nextTurns);
        BountyProgressRecord updated = new(characterId, dayNumber, slotIndex, BountySlotState.Accepted, 0);
        await _store.UpsertAsync(meta, ct).ConfigureAwait(false);
        await _store.UpsertAsync(updated, ct).ConfigureAwait(false);

        BountyContractTemplate[] nextTemplates = this.GetCharacterContracts(characterId, dayNumber, nextTurns);
        IReadOnlyList<BountyProgressRecord> refreshed = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        return (OpStatus.Ok, BuildEntries(nextTemplates, refreshed, countAvailableItems));
    }

    /// <summary>Abandons an accepted (unclaimed) daily bounty contract slot, returning it to available without refunding the daily turn.</summary>
    public async Task<(OpStatus Status, BountyContractEntry[] Entries)> AbandonAsync(
        Guid characterId,
        int dayNumber,
        byte slotIndex,
        Func<ushort, int>? countAvailableItems = null,
        CancellationToken ct = default)
    {
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        byte turnsUsed = ExtractDailyTurnsUsed(records);
        BountyContractTemplate[] templates = this.GetCharacterContracts(characterId, dayNumber, Math.Max(1, (int)turnsUsed));
        if (slotIndex >= DailySlotCount)
        {
            return (OpStatus.Invalid, BuildEntries(templates, records, countAvailableItems));
        }

        BountyProgressRecord? existing = FindSlot(records, slotIndex);
        if (existing is null || existing.State is not (BountySlotState.Accepted or BountySlotState.Completed))
        {
            return (OpStatus.Conflict, BuildEntries(templates, records, countAvailableItems));
        }

        BountyProgressRecord updated = new(characterId, dayNumber, slotIndex, BountySlotState.Available, 0);
        await _store.UpsertAsync(updated, ct).ConfigureAwait(false);
        IReadOnlyList<BountyProgressRecord> refreshed = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        return (OpStatus.Ok, BuildEntries(templates, refreshed, countAvailableItems));
    }

    /// <summary>
    /// Claims rewards for a completed contract slot and resets the slot to <see cref="BountySlotState.Available"/> so any rank can be repeated up to <see cref="MaxDailyTurns"/> times per day.
    /// </summary>
    public async Task<(OpStatus Status, BountyContractEntry[] Entries, BountyContractTemplate? ClaimedTemplate)> ClaimAsync(
        Guid characterId,
        int dayNumber,
        byte slotIndex,
        Func<ushort, ushort, bool>? tryConsumeItems = null,
        Action<int, int, ushort, ushort>? grantRewards = null,
        Func<ushort, int>? countAvailableItems = null,
        CancellationToken ct = default)
    {
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        byte turnsUsed = Math.Max((byte)1, ExtractDailyTurnsUsed(records));
        BountyContractTemplate[] templates = this.GetCharacterContracts(characterId, dayNumber, turnsUsed);
        if (slotIndex >= DailySlotCount)
        {
            return (OpStatus.Invalid, BuildEntries(templates, records, countAvailableItems), null);
        }

        BountyContractTemplate template = templates[slotIndex];
        BountyProgressRecord? existing = FindSlot(records, slotIndex);
        if (existing is null || existing.State == BountySlotState.Claimed)
        {
            return (OpStatus.Conflict, BuildEntries(templates, records, countAvailableItems), null);
        }

        if (template.ObjectiveKind == BountyObjectiveKind.DeliverMaterial)
        {
            if (existing.State is not (BountySlotState.Accepted or BountySlotState.Completed))
            {
                return (OpStatus.Conflict, BuildEntries(templates, records, countAvailableItems), null);
            }

            if (tryConsumeItems is not null && !tryConsumeItems(template.TargetId, template.RequiredCount))
            {
                return (OpStatus.Conflict, BuildEntries(templates, records, countAvailableItems), null);
            }
        }
        else if (existing.State != BountySlotState.Completed)
        {
            return (OpStatus.Conflict, BuildEntries(templates, records, countAvailableItems), null);
        }

        BountyProgressRecord reset = new(characterId, dayNumber, slotIndex, BountySlotState.Available, 0);
        await _store.UpsertAsync(reset, ct).ConfigureAwait(false);
        grantRewards?.Invoke(template.RewardGold, (int)Math.Min(int.MaxValue, template.RewardPotential), template.RewardItemId, template.RewardItemCount);

        IReadOnlyList<BountyProgressRecord> refreshed = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        return (OpStatus.Ok, BuildEntries(templates, refreshed, countAvailableItems), template);
    }

    /// <summary>
    /// Advances any accepted kill contracts matching <paramref name="monsterArchetypeId"/> and returns the slot indices
    /// that transitioned to <see cref="BountySlotState.Completed"/> on this kill.
    /// </summary>
    public async Task<IReadOnlyList<byte>> OnMonsterKilledAsync(
        Guid characterId,
        int dayNumber,
        ushort monsterArchetypeId,
        CancellationToken ct = default)
    {
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        byte turnsUsed = Math.Max((byte)1, ExtractDailyTurnsUsed(records));
        BountyContractTemplate[] templates = this.GetCharacterContracts(characterId, dayNumber, turnsUsed);
        List<byte> newlyCompleted = [];

        for (int i = 0; i < records.Count; i++)
        {
            BountyProgressRecord record = records[i];
            if (record.State != BountySlotState.Accepted || record.SlotIndex >= templates.Length)
            {
                continue;
            }

            BountyContractTemplate template = templates[record.SlotIndex];
            if (template.ObjectiveKind == BountyObjectiveKind.DeliverMaterial || template.TargetId != monsterArchetypeId)
            {
                continue;
            }

            ushort nextProgress = (ushort)Math.Min(template.RequiredCount, record.Progress + 1);
            BountySlotState nextState = nextProgress >= template.RequiredCount
                ? BountySlotState.Completed
                : BountySlotState.Accepted;

            BountyProgressRecord updated = new(characterId, dayNumber, record.SlotIndex, nextState, nextProgress);
            await _store.UpsertAsync(updated, ct).ConfigureAwait(false);

            if (nextState == BountySlotState.Completed)
            {
                newlyCompleted.Add(record.SlotIndex);
            }
        }

        return newlyCompleted;
    }

    /// <summary>Synchronously accepts a contract slot in a 4-slot in-memory buffer.</summary>
    public static OpStatus TryAcceptInMemory(
        Guid characterId,
        int dayNumber,
        byte slotIndex,
        BountyProgressRecord?[] slots,
        out BountyProgressRecord? updatedRecord)
    {
        ArgumentNullException.ThrowIfNull(slots);
        if (slotIndex >= DailySlotCount || slotIndex >= slots.Length)
        {
            updatedRecord = null;
            return OpStatus.Invalid;
        }

        BountyProgressRecord? existing = slots[slotIndex];
        if (HasActiveContract(slots) || (existing is not null && existing.State != BountySlotState.Available))
        {
            updatedRecord = null;
            return OpStatus.Conflict;
        }

        updatedRecord = new BountyProgressRecord(characterId, dayNumber, slotIndex, BountySlotState.Accepted, 0);
        slots[slotIndex] = updatedRecord;
        return OpStatus.Ok;
    }

    /// <summary>Synchronously abandons a contract slot in a 4-slot in-memory buffer.</summary>
    public static OpStatus TryAbandonInMemory(
        Guid characterId,
        int dayNumber,
        byte slotIndex,
        BountyProgressRecord?[] slots,
        out BountyProgressRecord? updatedRecord)
    {
        ArgumentNullException.ThrowIfNull(slots);
        if (slotIndex >= DailySlotCount || slotIndex >= slots.Length)
        {
            updatedRecord = null;
            return OpStatus.Invalid;
        }

        BountyProgressRecord? existing = slots[slotIndex];
        if (existing is null || existing.State is not (BountySlotState.Accepted or BountySlotState.Completed))
        {
            updatedRecord = null;
            return OpStatus.Conflict;
        }

        updatedRecord = new BountyProgressRecord(characterId, dayNumber, slotIndex, BountySlotState.Available, 0);
        slots[slotIndex] = updatedRecord;
        return OpStatus.Ok;
    }

    /// <summary>Synchronously claims a completed contract slot in a 4-slot in-memory buffer.</summary>
    public OpStatus TryClaimInMemory(
        Guid characterId,
        int dayNumber,
        byte slotIndex,
        BountyProgressRecord?[] slots,
        Func<ushort, ushort, bool>? tryConsumeItems,
        out BountyProgressRecord? updatedRecord,
        out BountyContractTemplate? claimedTemplate)
    {
        ArgumentNullException.ThrowIfNull(slots);
        if (slotIndex >= DailySlotCount || slotIndex >= slots.Length)
        {
            updatedRecord = null;
            claimedTemplate = null;
            return OpStatus.Invalid;
        }

        Span<BountyContractTemplate> templates = stackalloc BountyContractTemplate[DailySlotCount];
        this.FillCharacterContracts(characterId, dayNumber, templates);
        BountyContractTemplate template = templates[slotIndex];
        BountyProgressRecord? existing = slots[slotIndex];
        if (existing is null || existing.State == BountySlotState.Claimed)
        {
            updatedRecord = null;
            claimedTemplate = null;
            return OpStatus.Conflict;
        }

        if (template.ObjectiveKind == BountyObjectiveKind.DeliverMaterial)
        {
            if (existing.State is not (BountySlotState.Accepted or BountySlotState.Completed))
            {
                updatedRecord = null;
                claimedTemplate = null;
                return OpStatus.Conflict;
            }

            if (tryConsumeItems is not null && !tryConsumeItems(template.TargetId, template.RequiredCount))
            {
                updatedRecord = null;
                claimedTemplate = null;
                return OpStatus.Conflict;
            }
        }
        else if (existing.State != BountySlotState.Completed)
        {
            updatedRecord = null;
            claimedTemplate = null;
            return OpStatus.Conflict;
        }

        updatedRecord = new BountyProgressRecord(characterId, dayNumber, slotIndex, BountySlotState.Available, 0);
        slots[slotIndex] = updatedRecord;
        claimedTemplate = template;
        return OpStatus.Ok;
    }

    /// <summary>
    /// Synchronously advances accepted kill contracts in <paramref name="slots"/> with zero heap allocations.
    /// Returns the number of records written to <paramref name="updatedRecords"/>.
    /// </summary>
    public int AdvanceMonsterKillInMemory(
        Guid characterId,
        int dayNumber,
        ushort monsterArchetypeId,
        BountyProgressRecord?[] slots,
        Span<BountyProgressRecord> updatedRecords,
        Span<byte> newlyCompletedSlots,
        out int completedCount)
    {
        ArgumentNullException.ThrowIfNull(slots);
        Span<BountyContractTemplate> templates = stackalloc BountyContractTemplate[DailySlotCount];
        this.FillCharacterContracts(characterId, dayNumber, templates);
        int updatedCount = 0;
        completedCount = 0;

        int limit = Math.Min(DailySlotCount, Math.Min(slots.Length, templates.Length));
        for (byte i = 0; i < limit; i++)
        {
            BountyProgressRecord? record = slots[i];
            if (record is null || record.State != BountySlotState.Accepted)
            {
                continue;
            }

            BountyContractTemplate template = templates[i];
            if (template.ObjectiveKind == BountyObjectiveKind.DeliverMaterial || template.TargetId != monsterArchetypeId)
            {
                continue;
            }

            ushort nextProgress = (ushort)Math.Min(template.RequiredCount, record.Progress + 1);
            BountySlotState nextState = nextProgress >= template.RequiredCount
                ? BountySlotState.Completed
                : BountySlotState.Accepted;

            BountyProgressRecord updated = new(characterId, dayNumber, i, nextState, nextProgress);
            slots[i] = updated;
            if (updatedCount < updatedRecords.Length)
            {
                updatedRecords[updatedCount++] = updated;
            }

            if (nextState == BountySlotState.Completed && completedCount < newlyCompletedSlots.Length)
            {
                newlyCompletedSlots[completedCount++] = i;
            }
        }

        return updatedCount;
    }

    private static BountyProgressRecord? FindSlot(IReadOnlyList<BountyProgressRecord?> records, byte slotIndex)
    {
        for (int i = 0; i < records.Count; i++)
        {
            BountyProgressRecord? record = records[i];
            if (record is not null && record.SlotIndex == slotIndex)
            {
                return record;
            }
        }

        return null;
    }

    private static BountyContractEntry[] BuildEntries(
        ReadOnlySpan<BountyContractTemplate> templates,
        IReadOnlyList<BountyProgressRecord?> records,
        Func<ushort, int>? countAvailableItems) =>
        BuildEntries(
            templates,
            records,
            countAvailableItems,
            countAvailableItems is null ? null : static (fn, id) => fn!(id));

    private static BountyContractEntry[] BuildEntries<TState>(
        ReadOnlySpan<BountyContractTemplate> templates,
        IReadOnlyList<BountyProgressRecord?> records,
        TState state,
        Func<TState, ushort, int>? countAvailableItems)
    {
        BountyContractEntry[] entries = new BountyContractEntry[templates.Length];
        for (byte i = 0; i < templates.Length; i++)
        {
            BountyContractTemplate t = templates[i];
            BountyProgressRecord? r = FindSlot(records, i);
            BountySlotState slotState = r?.State ?? BountySlotState.Available;
            ushort progress = r is null ? (ushort)0 : Math.Min(r.Progress, t.RequiredCount);

            if (t.ObjectiveKind == BountyObjectiveKind.DeliverMaterial && countAvailableItems is not null)
            {
                int bagCount = Math.Max(0, countAvailableItems(state, t.TargetId));
                if (slotState == BountySlotState.Accepted)
                {
                    progress = (ushort)Math.Min(bagCount, t.RequiredCount);
                    if (bagCount >= t.RequiredCount)
                    {
                        slotState = BountySlotState.Completed;
                    }
                }
                else if (slotState == BountySlotState.Available)
                {
                    progress = (ushort)Math.Min(bagCount, t.RequiredCount);
                }
                else if (slotState is BountySlotState.Completed or BountySlotState.Claimed)
                {
                    progress = t.RequiredCount;
                }
            }

            // Mystery masking: unaccepted slots never leak target monster or kill count to the client;
            // exact rolled reward is only revealed on Claimed (otherwise show tier pool bounds).
            BountyTierSpec spec = BountyTierCatalog.ForSlot(i);
            ushort wireTarget = slotState == BountySlotState.Available ? (ushort)0 : t.TargetId;
            ushort wireRequired = slotState == BountySlotState.Available ? (ushort)0 : t.RequiredCount;
            ushort wireProgress = slotState == BountySlotState.Available ? (ushort)0 : progress;
            int wireGold = slotState == BountySlotState.Claimed ? t.RewardGold : spec.MinGold;
            int wireDiamonds = slotState == BountySlotState.Claimed ? t.RewardDiamonds : spec.MaxDiamonds;
            ushort wireItemId = slotState == BountySlotState.Claimed ? t.RewardItemId : (ushort)0;
            ushort wireItemCount = slotState == BountySlotState.Claimed ? t.RewardItemCount : (ushort)0;

            entries[i] = new BountyContractEntry(
                i,
                t.ObjectiveKind,
                slotState,
                wireTarget,
                wireRequired,
                wireProgress,
                wireGold,
                t.RewardPotential,
                wireItemId,
                wireItemCount,
                wireDiamonds);
        }

        return entries;
    }
}
