// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Progression.Achievements;

/// <summary>
/// One character's achievement progress (ADR-108): the counters, what is earned and the held title, with the rules that
/// change them. Not thread-safe.
/// </summary>
public sealed class AchievementProgress
{
    private readonly AchievementCatalog _catalog;
    private readonly uint[] _counters = new uint[AchievementCatalog.CounterCount];
    private readonly bool[] _earned;

    /// <summary>Initializes empty progress.</summary>
    /// <param name="catalog">The achievements.</param>
    public AchievementProgress(AchievementCatalog catalog)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _earned = new bool[catalog.Achievements.Count];
    }

    /// <summary>Initializes progress as it was saved; ids the catalog no longer has are dropped.</summary>
    /// <param name="catalog">The achievements.</param>
    /// <param name="counters">The counts, indexed by <see cref="AchievementCounter"/>.</param>
    /// <param name="earnedIds">The earned achievements.</param>
    /// <param name="titleId">The held title, or empty.</param>
    public AchievementProgress(AchievementCatalog catalog, ReadOnlySpan<uint> counters, IReadOnlyList<string> earnedIds, string titleId)
        : this(catalog)
    {
        ArgumentNullException.ThrowIfNull(earnedIds);
        ArgumentNullException.ThrowIfNull(titleId);
        counters.CopyTo(_counters);
        for (int i = 0; i < earnedIds.Count; i++)
        {
            int index = catalog.IndexOf(earnedIds[i]);
            if (index >= 0)
            {
                _earned[index] = true;
            }
        }

        this.TitleId = titleId;
    }

    /// <summary>Gets the counts, indexed by <see cref="AchievementCounter"/>.</summary>
    public ReadOnlySpan<uint> Counters => _counters;

    /// <summary>Gets the held title, or empty.</summary>
    public string TitleId { get; private set; } = string.Empty;

    /// <summary>Gets the earned achievements in catalog order.</summary>
    public string[] EarnedIds()
    {
        List<string> ids = [];
        for (int i = 0; i < _earned.Length; i++)
        {
            if (_earned[i])
            {
                ids.Add(_catalog.Achievements[i].Id);
            }
        }

        return [.. ids];
    }

    /// <summary>Adds to a counter, stopping at its maximum. Returns whether it changed.</summary>
    public bool Add(AchievementCounter counter, uint amount)
    {
        uint previous = _counters[(int)counter];
        return this.Reach(counter, previous > uint.MaxValue - amount ? uint.MaxValue : previous + amount);
    }

    /// <summary>Raises a counter to a best value. Returns whether it changed.</summary>
    public bool Reach(AchievementCounter counter, uint value)
    {
        if (value <= _counters[(int)counter])
        {
            return false;
        }

        _counters[(int)counter] = value;
        return true;
    }

    /// <summary>
    /// Earns what <paramref name="counter"/> now reaches. Returns the newly earned achievements, or
    /// <see langword="null"/> when there are none, without allocating.
    /// </summary>
    public List<AchievementDefinition>? Earn(AchievementCounter counter)
    {
        List<AchievementDefinition>? fired = null;
        uint value = _counters[(int)counter];
        ReadOnlySpan<AchievementDefinition> definitions = _catalog.For(counter);
        for (int i = 0; i < definitions.Length; i++)
        {
            AchievementDefinition definition = definitions[i];
            if (value < definition.Goal)
            {
                continue;
            }

            int index = _catalog.IndexOf(definition.Id);
            if (!_earned[index])
            {
                _earned[index] = true;
                (fired ??= []).Add(definition);
            }
        }

        return fired;
    }

    /// <summary>Holds <paramref name="titleId"/> (empty for none) when an earned achievement grants it.</summary>
    public bool TrySelectTitle(string titleId)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        if (titleId.Length > 0 && !this.Grants(titleId))
        {
            return false;
        }

        this.TitleId = titleId;
        return true;
    }

    /// <summary>
    /// Merges at load. This progress holds only what happened since the character came; it takes the saved progress,
    /// raises it to what the character already had, and counts what happened since on top.
    /// </summary>
    /// <param name="saved">The saved progress, or <see langword="null"/> when none was saved.</param>
    /// <param name="seeds">Values held now, indexed by counter.</param>
    /// <param name="history">Values held before the first record, indexed by counter.</param>
    /// <param name="changed">Whether the result differs from <paramref name="saved"/> and has to be saved.</param>
    /// <returns>
    /// The achievements to announce, or <see langword="null"/>: what the character already had is earned without a
    /// notice, what happened since is announced.
    /// </returns>
    public List<AchievementDefinition>? Merge(AchievementProgress? saved, ReadOnlySpan<uint> seeds, ReadOnlySpan<uint> history, out bool changed)
    {
        uint[] since = [.. _counters];
        Array.Clear(_counters);
        if (saved is not null)
        {
            saved._counters.CopyTo(_counters, 0);
            saved._earned.CopyTo(_earned, 0);
            this.TitleId = saved.TitleId;
        }

        changed = false;
        for (int i = 0; i < _counters.Length; i++)
        {
            AchievementCounter counter = (AchievementCounter)i;
            uint held = Math.Max(i < seeds.Length ? seeds[i] : 0U, i < history.Length ? history[i] : 0U);
            changed |= this.Reach(counter, held);
            changed |= this.Earn(counter) is not null;
        }

        List<AchievementDefinition>? announced = null;
        for (int i = 0; i < since.Length; i++)
        {
            AchievementCounter counter = (AchievementCounter)i;
            bool counted = since[i] > 0U && (IsBestValue(counter) ? this.Reach(counter, since[i]) : this.Add(counter, since[i]));
            changed |= counted;
            if (counted && this.Earn(counter) is { } fired)
            {
                (announced ??= []).AddRange(fired);
            }
        }

        if (this.TitleId.Length > 0 && !this.Grants(this.TitleId))
        {
            this.TitleId = string.Empty;
            changed = true;
        }

        return announced;
    }

    private static bool IsBestValue(AchievementCounter counter) =>
        counter is AchievementCounter.PowerStage or AchievementCounter.TowerFloor or AchievementCounter.Friends or AchievementCounter.GuildJoined
            or AchievementCounter.DeepRegions;

    private bool Grants(string titleId) =>
        _catalog.TryGetByTitle(titleId, out AchievementDefinition? definition) && _earned[_catalog.IndexOf(definition!.Id)];
}
