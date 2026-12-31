// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.Achievements.State;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Progression.Achievements;

namespace Carbon.Application.Achievements;

/// <summary>
/// What every character has counted and earned, and who is online. The book owns the only lock over them: it is a leaf,
/// so nothing is sent, loaded or saved while it is held, and only copies are let out.
/// </summary>
public sealed class AchievementBook
{
    private readonly Lock _gate = new();
    private readonly AchievementRoster _roster;

    /// <summary>Initializes a new instance of the <see cref="AchievementBook"/> class.</summary>
    /// <param name="catalog">The achievements.</param>
    public AchievementBook(AchievementCatalog catalog) =>
        _roster = new AchievementRoster(catalog ?? throw new ArgumentNullException(nameof(catalog)));

    /// <summary>
    /// Counts something done now. Returns <see langword="false"/> when it does not count at all. The view is made only
    /// when something was earned, so counting that earns nothing does not allocate.
    /// </summary>
    internal bool TryCount(
        Guid characterId, AchievementCounter counter, uint amount, bool sum, out AchievementView view, out List<AchievementDefinition>? earned)
    {
        view = default;
        earned = null;
        lock (_gate)
        {
            AchievementEntry entry = _roster.Entry(characterId);
            if (!entry.Tally.Counts(amount))
            {
                return false;
            }

            entry.IsDirty |= entry.Tally.Count(counter, amount, sum, out earned);
            if (earned is not null)
            {
                view = ViewLocked(entry);
            }

            return true;
        }
    }

    /// <summary>Takes a value already held. Returns what to show when that changed loaded progress.</summary>
    internal AchievementView? Hold(Guid characterId, AchievementCounter counter, uint value)
    {
        lock (_gate)
        {
            AchievementEntry entry = _roster.Entry(characterId);
            if (!entry.Tally.Hold(counter, value))
            {
                return null;
            }

            entry.IsDirty = true;
            return ViewLocked(entry);
        }
    }

    internal void SetCreative(Guid characterId, bool creative)
    {
        lock (_gate)
        {
            _roster.Entry(characterId).Tally.IsCreative = creative;
        }
    }

    /// <summary>Puts a character online; <see langword="false"/> when the connection already plays it (a zone change).</summary>
    internal bool TryEnter(
        ulong connectionId, Guid characterId, string characterName, out PlayerTitleWire[] titles, out AchievementView? own)
    {
        titles = [];
        own = null;
        lock (_gate)
        {
            if (_roster.Join(connectionId, characterId, characterName) is not { } entry)
            {
                return false;
            }

            titles = _roster.CopyTitles();
            if (entry.Tally.IsLoaded)
            {
                own = ViewLocked(entry, entry.Tally.Progress.TitleId.Length > 0 ? _roster.Others(connectionId) : null);
            }

            return true;
        }
    }

    internal void Leave(ulong connectionId)
    {
        lock (_gate)
        {
            _roster.Leave(connectionId);
        }
    }

    /// <summary>Reads an online player's progress; <see langword="false"/> when it plays no one.</summary>
    internal bool TryRead(ulong connectionId, out AchievementResult result, out AchievementView view)
    {
        result = AchievementResult.Ok;
        view = default;
        lock (_gate)
        {
            if (!_roster.TryGetOnline(connectionId, out AchievementEntry? entry))
            {
                return false;
            }

            result = entry.Tally.IsLoaded ? AchievementResult.Ok : AchievementResult.NotReady;
            view = ViewLocked(entry);
            return true;
        }
    }

    /// <summary>Chooses an online player's title; <see langword="false"/> when it plays no one.</summary>
    internal bool TrySelectTitle(ulong connectionId, string titleId, out AchievementResult result, out AchievementView view)
    {
        result = AchievementResult.Ok;
        view = default;
        lock (_gate)
        {
            if (!_roster.TryGetOnline(connectionId, out AchievementEntry? entry))
            {
                return false;
            }

            ulong[]? everyone = null;
            if (!entry.Tally.IsLoaded)
            {
                result = AchievementResult.NotReady;
            }
            else if (!entry.Tally.TrySelectTitle(titleId, out bool changed))
            {
                result = AchievementResult.NotEarned;
            }
            else if (changed)
            {
                entry.IsDirty = true;
                everyone = _roster.Connections;
            }

            view = ViewLocked(entry, everyone);
            return true;
        }
    }

    /// <summary>Gets the characters whose saved progress has not arrived.</summary>
    internal List<Guid> Unloaded()
    {
        List<Guid> unloaded = [];
        lock (_gate)
        {
            foreach (AchievementEntry entry in _roster.Entries)
            {
                if (!entry.Tally.IsLoaded)
                {
                    unloaded.Add(entry.CharacterId);
                }
            }
        }

        return unloaded;
    }

    /// <summary>Claims the load of a character, so only one runs at a time.</summary>
    internal bool TryBeginLoad(Guid characterId)
    {
        lock (_gate)
        {
            if (!_roster.TryGet(characterId, out AchievementEntry? entry) || entry.Tally.IsLoaded || entry.IsLoading)
            {
                return false;
            }

            entry.IsLoading = true;
            return true;
        }
    }

    /// <summary>Gives a failed load back, to be claimed again.</summary>
    internal void FailLoad(Guid characterId)
    {
        lock (_gate)
        {
            _roster.Entry(characterId).IsLoading = false;
        }
    }

    /// <summary>Merges what was read into a character; returns it with what is to be announced.</summary>
    internal AchievementView CompleteLoad(
        Guid characterId, AchievementProgress? saved, ReadOnlySpan<uint> history, out List<AchievementDefinition>? earned)
    {
        lock (_gate)
        {
            AchievementEntry entry = _roster.Entry(characterId);
            earned = entry.Tally.Load(saved, history, out bool changed);
            entry.IsDirty |= changed;
            entry.IsLoading = false;
            bool titled = entry.ConnectionId != 0UL && entry.Tally.Progress.TitleId.Length > 0;
            return ViewLocked(entry, titled ? _roster.Connections : null);
        }
    }

    /// <summary>Copies every loaded character that changed; they count as unchanged from now.</summary>
    internal List<AchievementView> TakeUnsaved()
    {
        List<AchievementView> changed = [];
        lock (_gate)
        {
            foreach (AchievementEntry entry in _roster.Entries)
            {
                if (entry.Tally.IsLoaded && entry.IsDirty)
                {
                    changed.Add(ViewLocked(entry));
                    entry.IsDirty = false;
                }
            }
        }

        return changed;
    }

    /// <summary>Marks a character as unsaved again after its save failed.</summary>
    internal void KeepUnsaved(Guid characterId)
    {
        lock (_gate)
        {
            _roster.Entry(characterId).IsDirty = true;
        }
    }

    /// <summary>Forgets the characters who left and have nothing unsaved.</summary>
    internal void ForgetSaved()
    {
        lock (_gate)
        {
            _roster.ForgetSaved();
        }
    }

    private static AchievementView ViewLocked(AchievementEntry entry, ulong[]? audience = null) => new(
        entry.CharacterId,
        entry.ConnectionId,
        entry.Name,
        entry.Tally.Progress.TitleId,
        [.. entry.Tally.Progress.Counters],
        entry.Tally.Progress.EarnedIds(),
        audience ?? []);
}
