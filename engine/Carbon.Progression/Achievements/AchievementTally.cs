// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Progression.Achievements;

/// <summary>
/// How one character's progress is counted while the saved progress may still be on its way (ADR-108): what counts,
/// what is earned, and what waits for the load. Not thread-safe.
/// </summary>
public sealed class AchievementTally
{
    private readonly uint[] _held = new uint[AchievementCatalog.CounterCount];

    /// <summary>Initializes an empty tally.</summary>
    /// <param name="catalog">The achievements.</param>
    public AchievementTally(AchievementCatalog catalog) => this.Progress = new AchievementProgress(catalog);

    /// <summary>Gets the progress; before <see cref="IsLoaded"/> only what happened since the tally was made.</summary>
    public AchievementProgress Progress { get; }

    /// <summary>Gets whether the saved progress has been merged in.</summary>
    public bool IsLoaded { get; private set; }

    /// <summary>Gets or sets whether the character plays in Creative Mode, which counts nothing.</summary>
    public bool IsCreative { get; set; }

    /// <summary>Gets whether an amount done now counts at all.</summary>
    public bool Counts(uint amount) => !this.IsCreative && amount > 0U;

    /// <summary>
    /// Counts something done now: added to the counter, or with <paramref name="sum"/> off a best value reached.
    /// Returns whether the progress changed. Nothing is earned before the load, and counting that earns nothing does
    /// not allocate.
    /// </summary>
    public bool Count(AchievementCounter counter, uint amount, bool sum, out List<AchievementDefinition>? earned)
    {
        earned = null;
        if (!this.Counts(amount) || !(sum ? this.Progress.Add(counter, amount) : this.Progress.Reach(counter, amount)))
        {
            return false;
        }

        if (this.IsLoaded)
        {
            earned = this.Progress.Earn(counter);
        }

        return true;
    }

    /// <summary>
    /// Takes a value the character already had: what it covers is earned without a notice, and before the load it
    /// waits. Returns whether loaded progress changed.
    /// </summary>
    public bool Hold(AchievementCounter counter, uint value)
    {
        if (this.IsCreative)
        {
            return false;
        }

        if (!this.IsLoaded)
        {
            _held[(int)counter] = Math.Max(_held[(int)counter], value);
            return false;
        }

        if (!this.Progress.Reach(counter, value))
        {
            return false;
        }

        _ = this.Progress.Earn(counter);
        return true;
    }

    /// <summary>
    /// Merges the saved progress in, once. History was earned before this session, so Creative Mode drops what was
    /// held now but never the history, which is read only until the first record.
    /// </summary>
    /// <param name="saved">The saved progress, or <see langword="null"/> when none was saved.</param>
    /// <param name="history">Values held before the first record, indexed by counter.</param>
    /// <param name="changed">Whether the result has to be saved.</param>
    /// <returns>The achievements to announce, or <see langword="null"/>.</returns>
    public List<AchievementDefinition>? Load(AchievementProgress? saved, ReadOnlySpan<uint> history, out bool changed)
    {
        ReadOnlySpan<uint> held = this.IsCreative ? default : _held;
        List<AchievementDefinition>? announced = this.Progress.Merge(saved, held, history, out changed);
        this.IsLoaded = true;
        return announced;
    }

    /// <summary>
    /// Chooses a title (empty for none). Returns <see langword="false"/> when nothing earned grants it;
    /// <paramref name="changed"/> is off when it was held already.
    /// </summary>
    public bool TrySelectTitle(string titleId, out bool changed)
    {
        changed = false;
        if (string.Equals(this.Progress.TitleId, titleId, StringComparison.Ordinal))
        {
            return true;
        }

        changed = this.Progress.TrySelectTitle(titleId);
        return changed;
    }
}
