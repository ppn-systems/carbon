// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Guilds;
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
        if (pkt.Replace)
        {
            _tags.Clear();
        }

        foreach (GuildTagWire row in pkt.Tags ?? [])
        {
            if (string.IsNullOrEmpty(row.Tag))
            {
                _ = _tags.Remove(row.Name ?? string.Empty);
            }
            else if (!string.IsNullOrEmpty(row.Name))
            {
                _tags[row.Name] = row.Tag;
            }
        }
    }

    /// <summary>Forgets every tag.</summary>
    public void ClearLocked() => _tags.Clear();
}
