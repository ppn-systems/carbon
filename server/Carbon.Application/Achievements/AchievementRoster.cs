// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Progression.Achievements;

namespace Carbon.Application.Achievements;

/// <summary>Which characters are kept, and which connection plays which. Not thread-safe: the book guards it.</summary>
internal sealed class AchievementRoster(AchievementCatalog catalog)
{
    private readonly Dictionary<Guid, AchievementEntry> _entries = [];
    private readonly Dictionary<ulong, AchievementEntry> _online = [];

    /// <summary>Gets every kept character.</summary>
    public Dictionary<Guid, AchievementEntry>.ValueCollection Entries => _entries.Values;

    /// <summary>Gets the connections that play a character.</summary>
    public ulong[] Connections => [.. _online.Keys];

    /// <summary>Gets a character, kept from now on.</summary>
    public AchievementEntry Entry(Guid characterId)
    {
        if (!_entries.TryGetValue(characterId, out AchievementEntry? entry))
        {
            entry = new AchievementEntry(characterId, catalog);
            _entries[characterId] = entry;
        }

        return entry;
    }

    public bool TryGet(Guid characterId, [MaybeNullWhen(false)] out AchievementEntry entry) => _entries.TryGetValue(characterId, out entry);

    public bool TryGetOnline(ulong connectionId, [MaybeNullWhen(false)] out AchievementEntry entry) => _online.TryGetValue(connectionId, out entry);

    /// <summary>
    /// Lets a connection play a character, taking it from any other. Returns <see langword="null"/> when the connection
    /// plays it already.
    /// </summary>
    public AchievementEntry? Join(ulong connectionId, Guid characterId, string characterName)
    {
        if (_online.TryGetValue(connectionId, out AchievementEntry? existing) && existing.CharacterId == characterId)
        {
            return null;
        }

        this.Leave(connectionId);
        AchievementEntry entry = this.Entry(characterId);
        _ = _online.Remove(entry.ConnectionId);
        entry.ConnectionId = connectionId;
        entry.Name = characterName;
        _online[connectionId] = entry;
        return entry;
    }

    public void Leave(ulong connectionId)
    {
        if (_online.Remove(connectionId, out AchievementEntry? entry))
        {
            entry.ConnectionId = 0UL;
        }
    }

    /// <summary>Gets the names and titles of everyone online who holds a title.</summary>
    public void CopyTitles(out string[] names, out string[] titleIds)
    {
        List<string> titled = [];
        List<string> titles = [];
        foreach (AchievementEntry online in _online.Values)
        {
            if (online.Tally.Progress.TitleId.Length > 0)
            {
                titled.Add(online.Name);
                titles.Add(online.Tally.Progress.TitleId);
            }
        }

        names = [.. titled];
        titleIds = [.. titles];
    }

    /// <summary>Gets every other connection that plays a character.</summary>
    public ulong[] Others(ulong connectionId)
    {
        List<ulong> others = new(_online.Count);
        foreach (ulong connection in _online.Keys)
        {
            if (connection != connectionId)
            {
                others.Add(connection);
            }
        }

        return [.. others];
    }

    /// <summary>Forgets the characters who left, are loaded and have nothing unsaved.</summary>
    public void ForgetSaved()
    {
        List<Guid> gone = [];
        foreach (AchievementEntry entry in _entries.Values)
        {
            if (entry.ConnectionId == 0UL && entry.Tally.IsLoaded && !entry.IsDirty)
            {
                gone.Add(entry.CharacterId);
            }
        }

        foreach (Guid id in gone)
        {
            _ = _entries.Remove(id);
        }
    }
}
