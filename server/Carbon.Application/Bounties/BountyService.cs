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

    private static readonly ushort[] s_overworldTargets = [101, 102, 103, 104, 105];
    private static readonly ushort[] s_cavernTargets = [141, 142, 143, 144];
    private static readonly ushort[] s_materialTargets = [6, 7, 102, 105, 254];
    private static readonly ushort[] s_bossOrEliteTargets = [108, 109, 114, 115, 116, 145];
    private static readonly ushort[] s_bonusRewardItems = [160, 161, 356, 357, 358, 359, 362];

    private readonly IGameplayEntropy _entropy;
    private readonly IBountyStore _store;

    /// <summary>Initializes a new instance of the <see cref="BountyService"/> class.</summary>
    /// <param name="entropy">Server-secret gameplay entropy source (ADR-026).</param>
    /// <param name="store">Persistent per-character bounty progress store.</param>
    public BountyService(IGameplayEntropy entropy, IBountyStore store)
    {
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>
    /// Deterministically generates the 4 daily bounty contracts for <paramref name="dayNumber"/>.
    /// </summary>
    /// <param name="dayNumber">Current world day number.</param>
    /// <returns>The 4 daily contract templates in slot order (<c>0..3</c>).</returns>
    public IReadOnlyList<BountyContractTemplate> GetDailyContracts(int dayNumber)
    {
        ulong dayKey = dayNumber < 0 ? 0UL : (ulong)dayNumber;
        DeterministicRandom rng = _entropy.KeyAt(dayKey).CreateRandom(BountyDomainTag, dayKey);

        ushort overworldTarget = s_overworldTargets[rng.NextInt(0, s_overworldTargets.Length)];
        ushort overworldCount = (ushort)rng.NextInt(5, 11);

        ushort cavernTarget = s_cavernTargets[rng.NextInt(0, s_cavernTargets.Length)];
        ushort cavernCount = (ushort)rng.NextInt(4, 9);

        ushort materialTarget = s_materialTargets[rng.NextInt(0, s_materialTargets.Length)];
        ushort materialCount = (ushort)rng.NextInt(8, 21);

        ushort bossTarget = s_bossOrEliteTargets[rng.NextInt(0, s_bossOrEliteTargets.Length)];
        ushort bossCount = 1;

        return
        [
            new BountyContractTemplate(
                BountyObjectiveKind.KillOverworldMonster,
                overworldTarget,
                overworldCount,
                RewardGold: 120 + (overworldCount * 10),
                RewardXp: 180 + (overworldCount * 15),
                RewardItemId: s_bonusRewardItems[rng.NextInt(0, s_bonusRewardItems.Length)],
                RewardItemCount: 2),
            new BountyContractTemplate(
                BountyObjectiveKind.KillCavernMonster,
                cavernTarget,
                cavernCount,
                RewardGold: 180 + (cavernCount * 15),
                RewardXp: 260 + (cavernCount * 20),
                RewardItemId: s_bonusRewardItems[rng.NextInt(0, s_bonusRewardItems.Length)],
                RewardItemCount: 2),
            new BountyContractTemplate(
                BountyObjectiveKind.DeliverMaterial,
                materialTarget,
                materialCount,
                RewardGold: 140 + (materialCount * 6),
                RewardXp: 150 + (materialCount * 8),
                RewardItemId: s_bonusRewardItems[rng.NextInt(0, s_bonusRewardItems.Length)],
                RewardItemCount: 3),
            new BountyContractTemplate(
                BountyObjectiveKind.KillBossOrElite,
                bossTarget,
                bossCount,
                RewardGold: 450,
                RewardXp: 650,
                RewardItemId: 362,
                RewardItemCount: 1),
        ];
    }

    /// <summary>Loads the character's current daily bounty board entries.</summary>
    public async Task<BountyContractEntry[]> QueryAsync(Guid characterId, int dayNumber, CancellationToken ct = default)
    {
        IReadOnlyList<BountyContractTemplate> templates = this.GetDailyContracts(dayNumber);
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        return BuildEntries(templates, records);
    }

    /// <summary>Accepts an available daily bounty contract slot.</summary>
    public async Task<(OpStatus Status, BountyContractEntry[] Entries)> AcceptAsync(
        Guid characterId,
        int dayNumber,
        byte slotIndex,
        CancellationToken ct = default)
    {
        IReadOnlyList<BountyContractTemplate> templates = this.GetDailyContracts(dayNumber);
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        if (slotIndex >= DailySlotCount)
        {
            return (OpStatus.Invalid, BuildEntries(templates, records));
        }

        BountyProgressRecord? existing = FindSlot(records, slotIndex);
        if (existing is not null && existing.State != BountySlotState.Available)
        {
            return (OpStatus.Conflict, BuildEntries(templates, records));
        }

        BountyProgressRecord updated = new(characterId, dayNumber, slotIndex, BountySlotState.Accepted, 0);
        await _store.UpsertAsync(updated, ct).ConfigureAwait(false);
        IReadOnlyList<BountyProgressRecord> refreshed = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        return (OpStatus.Ok, BuildEntries(templates, refreshed));
    }

    /// <summary>Abandons an accepted (unclaimed) daily bounty contract slot, returning it to available.</summary>
    public async Task<(OpStatus Status, BountyContractEntry[] Entries)> AbandonAsync(
        Guid characterId,
        int dayNumber,
        byte slotIndex,
        CancellationToken ct = default)
    {
        IReadOnlyList<BountyContractTemplate> templates = this.GetDailyContracts(dayNumber);
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        if (slotIndex >= DailySlotCount)
        {
            return (OpStatus.Invalid, BuildEntries(templates, records));
        }

        BountyProgressRecord? existing = FindSlot(records, slotIndex);
        if (existing is null || existing.State is not (BountySlotState.Accepted or BountySlotState.Completed))
        {
            return (OpStatus.Conflict, BuildEntries(templates, records));
        }

        BountyProgressRecord updated = new(characterId, dayNumber, slotIndex, BountySlotState.Available, 0);
        await _store.UpsertAsync(updated, ct).ConfigureAwait(false);
        IReadOnlyList<BountyProgressRecord> refreshed = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        return (OpStatus.Ok, BuildEntries(templates, refreshed));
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
        CancellationToken ct = default)
    {
        IReadOnlyList<BountyContractTemplate> templates = this.GetDailyContracts(dayNumber);
        IReadOnlyList<BountyProgressRecord> records = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        if (slotIndex >= DailySlotCount)
        {
            return (OpStatus.Invalid, BuildEntries(templates, records), null);
        }

        BountyContractTemplate template = templates[slotIndex];
        BountyProgressRecord? existing = FindSlot(records, slotIndex);
        if (existing is null || existing.State == BountySlotState.Claimed)
        {
            return (OpStatus.Conflict, BuildEntries(templates, records), null);
        }

        if (template.ObjectiveKind == BountyObjectiveKind.DeliverMaterial)
        {
            if (existing.State is not (BountySlotState.Accepted or BountySlotState.Completed))
            {
                return (OpStatus.Conflict, BuildEntries(templates, records), null);
            }

            if (tryConsumeItems is not null && !tryConsumeItems(template.TargetId, template.RequiredCount))
            {
                return (OpStatus.Conflict, BuildEntries(templates, records), null);
            }
        }
        else if (existing.State != BountySlotState.Completed)
        {
            return (OpStatus.Conflict, BuildEntries(templates, records), null);
        }

        BountyProgressRecord claimed = new(characterId, dayNumber, slotIndex, BountySlotState.Claimed, template.RequiredCount);
        await _store.UpsertAsync(claimed, ct).ConfigureAwait(false);
        grantRewards?.Invoke(template.RewardGold, template.RewardXp, template.RewardItemId, template.RewardItemCount);

        IReadOnlyList<BountyProgressRecord> refreshed = await _store.LoadByCharacterDayAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        return (OpStatus.Ok, BuildEntries(templates, refreshed), template);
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

    private static BountyProgressRecord? FindSlot(IReadOnlyList<BountyProgressRecord> records, byte slotIndex)
    {
        for (int i = 0; i < records.Count; i++)
        {
            if (records[i].SlotIndex == slotIndex)
            {
                return records[i];
            }
        }

        return null;
    }

    private static BountyContractEntry[] BuildEntries(
        IReadOnlyList<BountyContractTemplate> templates,
        IReadOnlyList<BountyProgressRecord> records)
    {
        BountyContractEntry[] entries = new BountyContractEntry[templates.Count];
        for (byte i = 0; i < templates.Count; i++)
        {
            BountyContractTemplate t = templates[i];
            BountyProgressRecord? r = FindSlot(records, i);
            BountySlotState state = r?.State ?? BountySlotState.Available;
            ushort progress = r is null ? (ushort)0 : Math.Min(r.Progress, t.RequiredCount);
            entries[i] = new BountyContractEntry(
                i,
                t.ObjectiveKind,
                state,
                t.TargetId,
                t.RequiredCount,
                progress,
                t.RewardGold,
                t.RewardXp,
                t.RewardItemId,
                t.RewardItemCount);
        }

        return entries;
    }
}
