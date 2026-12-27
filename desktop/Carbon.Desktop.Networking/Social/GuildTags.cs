// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Guilds.S2C;

namespace Carbon.Desktop.Networking.Social;

/// <summary>The guild tag each player name carries. The caller holds the lock of the social state.</summary>
internal sealed class GuildTags
{
    private readonly Dictionary<string, string> _tags = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the tag of a player, or nothing.</summary>
    public string OfLocked(string playerName) =>
        !string.IsNullOrEmpty(playerName) && _tags.TryGetValue(playerName, out string? tag) ? tag : string.Empty;

    /// <summary>Takes pushed tags.</summary>
    public void TakeLocked(GuildTagsChangedEvent pkt)
    {
        string[] names = pkt.Names ?? [];
        if (pkt.Replace)
        {
            _tags.Clear();
        }

        for (int i = 0; i < names.Length; i++)
        {
            string tag = Column.At(pkt.Tags, i, string.Empty) ?? string.Empty;
            if (tag.Length == 0)
            {
                _ = _tags.Remove(names[i] ?? string.Empty);
            }
            else if (!string.IsNullOrEmpty(names[i]))
            {
                _tags[names[i]] = tag;
            }
        }
    }

    /// <summary>Forgets every tag.</summary>
    public void ClearLocked() => _tags.Clear();
}
