// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Loot;

/// <summary>
/// The weighted entries of a table that a monster of one level can drop, and the pick among them. A raised rare share
/// (ADR-202 D3) is taken among these entries alone, so it is the same factor at every level. Nothing is allocated.
/// </summary>
internal readonly ref struct WeightedLootPool
{
    private const int Whole = 100;

    private readonly ReadOnlySpan<LootEntry> _entries;
    private readonly int _level;
    private readonly int _nothing;
    private readonly int _total;
    private readonly int _rare;
    private readonly int _percent;

    public WeightedLootPool(LootTable table, int level)
    {
        _entries = table.Weighted;
        _level = level;
        _nothing = table.NothingWeight;
        _percent = table.RareSharePercent;
        _total = _nothing;
        for (int i = 0; i < _entries.Length; i++)
        {
            if (_entries[i].AllowsLevel(level))
            {
                _total += _entries[i].Weight;
                _rare += _entries[i].Rare ? _entries[i].Weight : 0;
            }
        }
    }

    public bool IsEmpty => _total <= 0;

    /// <summary>The chance that a pick is rare, as a fraction: the share times the percent, at most the whole.</summary>
    public (long Chances, long Of) RareOdds => (Math.Min((long)_percent * _rare, (long)Whole * _total), (long)Whole * _total);

    /// <summary>The index of the picked entry, or -1 for nothing.</summary>
    public int Pick(ref DeterministicRandom random)
    {
        // At the usual share one number decides, as it does in a world of no rules.
        if (_percent == Whole || _rare == 0)
        {
            return this.Walk(_total, _nothing, only: null, ref random);
        }

        (long chances, long of) = this.RareOdds;
        return random.NextULong() % (ulong)of < (ulong)chances
            ? this.Walk(_rare, 0, only: true, ref random)
            : this.Walk(_total - _rare, _nothing, only: false, ref random);
    }

    private int Walk(int weight, int nothing, bool? only, ref DeterministicRandom random)
    {
        if (weight <= 0)
        {
            return -1;
        }

        // Nothing is the first entry of the walk.
        WeightedPick pick = WeightedPick.Draw(weight, ref random);
        if (pick.Takes(nothing))
        {
            return -1;
        }

        for (int i = 0; i < _entries.Length; i++)
        {
            LootEntry entry = _entries[i];
            if (entry.AllowsLevel(_level) && (only is null || entry.Rare == only) && pick.Takes(entry.Weight))
            {
                return i;
            }
        }

        return -1;
    }
}
