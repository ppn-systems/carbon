// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities;
using Carbon.Data.Registry;
using Carbon.Progression.Skills;

namespace Carbon.Progression.Characters;

/// <summary>
/// Mutable, extensible character attribute &amp; skill mastery progression container replacing fixed
/// <c>Skill1..Skill3</c> and <c>Vit..Agi</c> positional scalars.
/// </summary>
public sealed class CharacterProgressionState
{
    /// <summary>Maximum attribute slot count backed directly in a flat array for zero-alloc hot-path reads.</summary>
    public const int MaxAttributeSlots = 16;

    /// <summary>Number of active skill slots shown on the player's HUD bar (ADR-048).</summary>
    public const int MaxEquippedSkillSlots = 9;

    private readonly uint[] _attributePoints = new uint[MaxAttributeSlots];
    private readonly ushort[] _equippedSkillSlots = new ushort[MaxEquippedSkillSlots];
    private readonly Dictionary<ushort, byte> _skillRanks = new(8);

    /// <summary>Gets or sets unlocked skill bitmask (<c>1..64</c>).</summary>
    public CharacterSkillMask UnlockedSkillMask { get; private set; }

    /// <summary>Skill ID currently in timed training (0 when idle, ADR-080).</summary>
    public ushort TrainingSkillId { get; private set; }

    /// <summary>Target rank being trained (0 when idle, ADR-080).</summary>
    public byte TrainingTargetRank { get; private set; }

    /// <summary>UTC Unix milliseconds when active skill training finishes (0 when idle, ADR-080).</summary>
    public long TrainingFinishUtcMs { get; private set; }

    /// <summary>Gets whether a timed skill training is currently active.</summary>
    public bool IsTrainingSkill => this.TrainingSkillId != 0 && this.TrainingTargetRank > 0 && this.TrainingFinishUtcMs > 0L;

    /// <summary>
    /// Gets a counter that changes on every mutation, so derived data (such as the serialized blob) can be cached
    /// and reused until the state changes.
    /// </summary>
    public uint Revision { get; private set; }

    /// <summary>Learned skill ranks, read by the binary codec without copying.</summary>
    internal Dictionary<ushort, byte> SkillRanks => _skillRanks;

    /// <summary>Blob cached by <c>CharacterProgressionBinaryCodec.GetOrSerializeShared</c>.</summary>
    internal byte[]? CachedBlob { get; set; }

    /// <summary>The <see cref="Revision"/> that <see cref="CachedBlob"/> was built from.</summary>
    internal uint CachedBlobRevision { get; set; }

    internal ushort[]? CachedEquippedArray { get; set; }

    internal uint CachedEquippedRevision { get; set; }

    /// <summary>Returns a shared read-only snapshot of the 9 equipped active skill slots, rebuilding only when <see cref="Revision"/> changes.</summary>
    public ReadOnlyMemory<ushort> GetOrSerializeEquippedSkillsShared()
    {
        if (this.CachedEquippedArray is not null && this.CachedEquippedRevision == this.Revision)
        {
            return this.CachedEquippedArray;
        }

        ushort[] copy = new ushort[MaxEquippedSkillSlots];
        _equippedSkillSlots.CopyTo(copy, 0);
        this.CachedEquippedArray = copy;
        this.CachedEquippedRevision = this.Revision;
        return copy;
    }

    /// <summary>Returns allocated upgrade steps for <paramref name="attr"/>.</summary>
    public uint GetAttribute(PrimaryAttributeId attr)
    {
        int idx = (int)attr;
        return (uint)idx < MaxAttributeSlots ? _attributePoints[idx] : 0U;
    }

    /// <summary>Sets allocated upgrade steps for <paramref name="attr"/>.</summary>
    public void SetAttribute(PrimaryAttributeId attr, uint points)
    {
        int idx = (int)attr;
        if ((uint)idx < MaxAttributeSlots)
        {
            _attributePoints[idx] = points;
            this.Revision++;
        }
    }

    /// <summary>Adds <paramref name="delta"/> upgrade steps to <paramref name="attr"/> with saturation.</summary>
    public void AddAttribute(PrimaryAttributeId attr, uint delta)
    {
        int idx = (int)attr;
        if ((uint)idx < MaxAttributeSlots)
        {
            ulong next = Math.Min(uint.MaxValue, (ulong)_attributePoints[idx] + delta);
            _attributePoints[idx] = (uint)next;
            this.Revision++;
        }
    }

    /// <summary>Gets total attribute steps spent across all attributes.</summary>
    public ulong GetTotalSpentAttributePoints()
    {
        ulong sum = 0UL;
        for (int i = 0; i < MaxAttributeSlots; i++)
        {
            sum += _attributePoints[i];
        }

        return sum;
    }

    /// <summary>Sets the active timed skill training state (ADR-080).</summary>
    public void SetTraining(ushort skillId, byte targetRank, long finishUtcMs)
    {
        this.TrainingSkillId = skillId;
        this.TrainingTargetRank = targetRank;
        this.TrainingFinishUtcMs = finishUtcMs;
        this.Revision++;
    }

    /// <summary>Clears any active timed skill training state (ADR-080).</summary>
    public void ClearTraining()
    {
        if (this.TrainingSkillId != 0 || this.TrainingTargetRank != 0 || this.TrainingFinishUtcMs != 0L)
        {
            this.TrainingSkillId = 0;
            this.TrainingTargetRank = 0;
            this.TrainingFinishUtcMs = 0L;
            this.Revision++;
        }
    }

    /// <summary>Gets learned mastery rank for <paramref name="skillId"/> (<c>0</c> = locked).</summary>
    public byte GetSkillRank(ushort skillId) =>
        _skillRanks.TryGetValue(skillId, out byte rank) ? rank : (byte)0;

    /// <summary>Returns whether <paramref name="skillId"/> has at least rank <c>1</c>.</summary>
    public bool IsSkillUnlocked(ushort skillId) =>
        this.GetSkillRank(skillId) > 0 || CharacterSkillMasks.HasSkill(this.UnlockedSkillMask, skillId);

    /// <summary>Sets learned mastery rank for <paramref name="skillId"/> and synchronizes <see cref="UnlockedSkillMask"/>.</summary>
    public void SetSkillRank(ushort skillId, byte rank)
    {
        CharacterSkillMask bit = CharacterSkillMasks.BitForSkill(skillId);
        this.Revision++;
        if (rank == 0)
        {
            _ = _skillRanks.Remove(skillId);
            this.UnlockedSkillMask &= ~bit;
            return;
        }

        _skillRanks[skillId] = rank;
        this.UnlockedSkillMask |= bit;
    }

    /// <summary>Gets the skill ID assigned to active bar slot <paramref name="slotIndex"/> (<c>0</c> if empty).</summary>
    public ushort GetEquippedSkill(int slotIndex) =>
        (uint)slotIndex < MaxEquippedSkillSlots ? _equippedSkillSlots[slotIndex] : (ushort)0;

    /// <summary>Assigns <paramref name="skillId"/> (<c>0</c> = empty) to active bar slot <paramref name="slotIndex"/>, swapping out any duplicate assignment.</summary>
    public void SetEquippedSkill(int slotIndex, ushort skillId)
    {
        if ((uint)slotIndex >= MaxEquippedSkillSlots)
        {
            return;
        }

        if (skillId != 0)
        {
            for (int i = 0; i < MaxEquippedSkillSlots; i++)
            {
                if (i != slotIndex && _equippedSkillSlots[i] == skillId)
                {
                    _equippedSkillSlots[i] = _equippedSkillSlots[slotIndex];
                    break;
                }
            }
        }

        _equippedSkillSlots[slotIndex] = skillId;
        this.Revision++;
    }

    internal void ClearEquippedSlotsDirect() => Array.Clear(_equippedSkillSlots);

    internal void SetEquippedSlotDirect(int slotIndex, ushort skillId)
    {
        if ((uint)slotIndex < MaxEquippedSkillSlots)
        {
            _equippedSkillSlots[slotIndex] = skillId;
        }
    }

    internal void BumpRevision() => this.Revision++;

    /// <summary>Automatically places <paramref name="skillId"/> into the first empty bar slot if not already equipped.</summary>
    public bool TryAutoAssignSkill(ushort skillId)
    {
        if (skillId == 0)
        {
            return false;
        }

        for (int i = 0; i < MaxEquippedSkillSlots; i++)
        {
            if (_equippedSkillSlots[i] == skillId)
            {
                return false;
            }
        }

        for (int i = 0; i < MaxEquippedSkillSlots; i++)
        {
            if (_equippedSkillSlots[i] == 0)
            {
                _equippedSkillSlots[i] = skillId;
                this.Revision++;
                return true;
            }
        }

        return false;
    }

    /// <summary>Copies up to <see cref="MaxEquippedSkillSlots"/> active skill IDs into <paramref name="destination"/>.</summary>
    public void CopyEquippedSkills(Span<ushort> destination)
    {
        int count = Math.Min(destination.Length, MaxEquippedSkillSlots);
        _equippedSkillSlots.AsSpan(0, count).CopyTo(destination);
    }

    /// <summary>Gets total cumulative skill points invested across all upgraded skill ranks.</summary>
    public int GetTotalSpentSkillPoints(DefinitionRegistry<ushort, SkillDefinition>? skills = null)
    {
        DefinitionRegistry<ushort, SkillDefinition> catalog = skills ?? SkillCatalog.Skills;
        int sum = 0;
        foreach (KeyValuePair<ushort, byte> kvp in _skillRanks)
        {
            bool isPassive = catalog.TryGet(kvp.Key, out SkillDefinition? def) && def.IsPassive;
            sum += CharacterProgressionPolicy.GetCumulativeUpgradeCost(kvp.Value, isPassive);
        }

        return sum;
    }

    /// <summary>Enumerates all non-zero attribute allocations (<c>AttributeId, Points</c>).</summary>
    internal void CopyNonZeroAttributes(List<(PrimaryAttributeId Id, uint Points)> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();
        for (int i = 0; i < MaxAttributeSlots; i++)
        {
            if (_attributePoints[i] > 0U)
            {
                destination.Add(((PrimaryAttributeId)i, _attributePoints[i]));
            }
        }
    }

    /// <summary>Enumerates all learned skills (<c>SkillId, Rank</c>).</summary>
    internal void CopyLearnedSkills(List<(ushort SkillId, byte Rank)> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();
        foreach (KeyValuePair<ushort, byte> kvp in _skillRanks)
        {
            if (kvp.Value > 0)
            {
                destination.Add((kvp.Key, kvp.Value));
            }
        }
    }

    /// <summary>Resets all attribute allocations, skill ranks, equipped slots, training state, and unlock flags to empty.</summary>
    public void Clear()
    {
        Array.Clear(_attributePoints);
        Array.Clear(_equippedSkillSlots);
        _skillRanks.Clear();
        this.UnlockedSkillMask = CharacterSkillMask.None;
        this.TrainingSkillId = 0;
        this.TrainingTargetRank = 0;
        this.TrainingFinishUtcMs = 0L;
        this.Revision++;
    }

    /// <summary>Copies all state into <paramref name="destination"/> without mutating source.</summary>
    public void CopyTo(CharacterProgressionState destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        Array.Copy(_attributePoints, destination._attributePoints, MaxAttributeSlots);
        Array.Copy(_equippedSkillSlots, destination._equippedSkillSlots, MaxEquippedSkillSlots);
        destination._skillRanks.Clear();
        foreach (KeyValuePair<ushort, byte> kvp in _skillRanks)
        {
            destination._skillRanks[kvp.Key] = kvp.Value;
        }

        destination.UnlockedSkillMask = this.UnlockedSkillMask;
        destination.TrainingSkillId = this.TrainingSkillId;
        destination.TrainingTargetRank = this.TrainingTargetRank;
        destination.TrainingFinishUtcMs = this.TrainingFinishUtcMs;
        destination.Revision++;
    }

    /// <summary>Forces synchronization of <see cref="UnlockedSkillMask"/> from loaded skill ranks.</summary>
    public void SetUnlockedSkillMask(CharacterSkillMask mask)
    {
        this.UnlockedSkillMask = mask;
        this.Revision++;
    }
}
