// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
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
    /// <summary>Number of contract slots offered on the daily bounty board.</summary>
    public const int DailySlotCount = 4;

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

    private BountyContractTemplate[] GetOrCreateDailyContractsArray(int dayNumber)
    {
        BountyBoardPolicy policy = _policy;
        DailyContractCache? cached = Volatile.Read(ref _dailyCache);
        if (cached is not null && cached.DayNumber == dayNumber && ReferenceEquals(cached.Policy, policy))
        {
            return cached.Templates;
        }

        ulong dayKey = dayNumber < 0 ? 0UL : (ulong)dayNumber;
        DeterministicRandom rng = _entropy.KeyAt(dayKey).CreateRandom(BountyDomainTag, dayKey);

        ushort overworldTarget = policy.OverworldTargets[rng.NextInt(0, policy.OverworldTargets.Length)];
        ushort overworldCount = (ushort)rng.NextInt(5, 11);

        ushort cavernTarget = policy.CavernTargets[rng.NextInt(0, policy.CavernTargets.Length)];
        ushort cavernCount = (ushort)rng.NextInt(4, 9);

        ushort materialTarget = policy.MaterialTargets[rng.NextInt(0, policy.MaterialTargets.Length)];
        ushort materialCount = (ushort)rng.NextInt(8, 21);

        ushort bossTarget = policy.BossOrEliteTargets[rng.NextInt(0, policy.BossOrEliteTargets.Length)];
        ushort bossCount = 1;

        BountyContractTemplate[] templates =
        [
            new BountyContractTemplate(
                BountyObjectiveKind.KillOverworldMonster,
                overworldTarget,
                overworldCount,
                RewardGold: 120 + (overworldCount * 10),
                RewardPotential: 1_500UL + (ulong)(overworldCount * 150),
                RewardItemId: policy.BonusRewardItems[rng.NextInt(0, policy.BonusRewardItems.Length)],
                RewardItemCount: 2,
                RewardDiamonds: 3),
            new BountyContractTemplate(
                BountyObjectiveKind.KillCavernMonster,
                cavernTarget,
                cavernCount,
                RewardGold: 180 + (cavernCount * 15),
                RewardPotential: 3_000UL + (ulong)(cavernCount * 250),
                RewardItemId: policy.BonusRewardItems[rng.NextInt(0, policy.BonusRewardItems.Length)],
                RewardItemCount: 2,
                RewardDiamonds: 5),
            new BountyContractTemplate(
                BountyObjectiveKind.DeliverMaterial,
                materialTarget,
                materialCount,
                RewardGold: 140 + (materialCount * 6),
                RewardPotential: 1_200UL + (ulong)(materialCount * 100),
                RewardItemId: policy.BonusRewardItems[rng.NextInt(0, policy.BonusRewardItems.Length)],
                RewardItemCount: 3,
                RewardDiamonds: 2),
            new BountyContractTemplate(
                BountyObjectiveKind.KillBossOrElite,
                bossTarget,
                bossCount,
                RewardGold: 450,
                RewardPotential: 8_000UL,
                RewardItemId: policy.BossRewardItemId,
                RewardItemCount: 1,
                RewardDiamonds: 10),
        ];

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
        BountyContractTemplate[] templates = this.GetOrCreateDailyContractsArray(dayNumber);
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        return BuildEntries(templates, records, countAvailableItems);
    }

    /// <summary>Accepts an available daily bounty contract slot.</summary>
    public async Task<(OpStatus Status, BountyContractEntry[] Entries)> AcceptAsync(
        Guid characterId,
        int dayNumber,
        byte slotIndex,
        Func<ushort, int>? countAvailableItems = null,
        CancellationToken ct = default)
    {
        BountyContractTemplate[] templates = this.GetOrCreateDailyContractsArray(dayNumber);
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        if (slotIndex >= DailySlotCount)
        {
            return (OpStatus.Invalid, BuildEntries(templates, records, countAvailableItems));
        }

        BountyProgressRecord? existing = FindSlot(records, slotIndex);
        if (existing is not null && existing.State != BountySlotState.Available)
        {
            return (OpStatus.Conflict, BuildEntries(templates, records, countAvailableItems));
        }

        BountyProgressRecord updated = new(characterId, dayNumber, slotIndex, BountySlotState.Accepted, 0);
        await _store.UpsertAsync(updated, ct).ConfigureAwait(false);
        IReadOnlyList<BountyProgressRecord> refreshed = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        return (OpStatus.Ok, BuildEntries(templates, refreshed, countAvailableItems));
    }

    /// <summary>Abandons an accepted (unclaimed) daily bounty contract slot, returning it to available.</summary>
    public async Task<(OpStatus Status, BountyContractEntry[] Entries)> AbandonAsync(
        Guid characterId,
        int dayNumber,
        byte slotIndex,
        Func<ushort, int>? countAvailableItems = null,
        CancellationToken ct = default)
    {
        BountyContractTemplate[] templates = this.GetOrCreateDailyContractsArray(dayNumber);
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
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
    /// Claims rewards for a completed contract slot. For <see cref="BountyObjectiveKind.DeliverMaterial"/>,
    /// <paramref name="tryConsumeItems"/> is invoked to consume the required items from the player's bag.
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
        BountyContractTemplate[] templates = this.GetOrCreateDailyContractsArray(dayNumber);
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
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

        BountyProgressRecord claimed = new(characterId, dayNumber, slotIndex, BountySlotState.Claimed, template.RequiredCount);
        await _store.UpsertAsync(claimed, ct).ConfigureAwait(false);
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
        IReadOnlyList<BountyContractTemplate> templates = this.GetDailyContracts(dayNumber);
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        List<byte> newlyCompleted = [];

        for (int i = 0; i < records.Count; i++)
        {
            BountyProgressRecord record = records[i];
            if (record.State != BountySlotState.Accepted || record.SlotIndex >= templates.Count)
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
        if (existing is not null && existing.State != BountySlotState.Available)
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

        IReadOnlyList<BountyContractTemplate> templates = this.GetDailyContracts(dayNumber);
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

        updatedRecord = new BountyProgressRecord(characterId, dayNumber, slotIndex, BountySlotState.Claimed, template.RequiredCount);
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
        ReadOnlySpan<BountyContractTemplate> templates = this.GetDailyContractsSpan(dayNumber);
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

            entries[i] = new BountyContractEntry(
                i,
                t.ObjectiveKind,
                slotState,
                t.TargetId,
                t.RequiredCount,
                progress,
                t.RewardGold,
                t.RewardPotential,
                t.RewardItemId,
                t.RewardItemCount,
                t.RewardDiamonds);
        }

        return entries;
    }
}
