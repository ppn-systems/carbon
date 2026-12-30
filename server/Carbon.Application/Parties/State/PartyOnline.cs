// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.Parties.State;

/// <summary>Who is online, by connection and by name, as the parties see them. Its caller guards it.</summary>
internal sealed class PartyOnline
{
    private readonly Dictionary<ulong, (Guid Id, string Name)> _online = [];
    private readonly Dictionary<string, ulong> _byName = new(StringComparer.OrdinalIgnoreCase);

    public bool TryGet(ulong connectionId, out (Guid Id, string Name) player) => _online.TryGetValue(connectionId, out player);

    public bool TryFind(string name, out ulong connectionId, out (Guid Id, string Name) player)
    {
        player = default;
        return _byName.TryGetValue(name, out connectionId) && _online.TryGetValue(connectionId, out player);
    }

    public bool TryFind(Guid characterId, out ulong connectionId, out string name)
    {
        foreach (KeyValuePair<ulong, (Guid Id, string Name)> entry in _online)
        {
            if (entry.Value.Id == characterId)
            {
                connectionId = entry.Key;
                name = entry.Value.Name;
                return true;
            }
        }

        connectionId = 0UL;
        name = string.Empty;
        return false;
    }

    public void Add(ulong connectionId, Guid characterId, string name)
    {
        _online[connectionId] = (characterId, name);
        _byName[name] = connectionId;
    }

    public bool TryRemove(ulong connectionId, out (Guid Id, string Name) player)
    {
        if (!_online.Remove(connectionId, out player))
        {
            return false;
        }

        if (_byName.TryGetValue(player.Name, out ulong current) && current == connectionId)
        {
            _ = _byName.Remove(player.Name);
        }

        return true;
    }
}
