// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Abstractions.Commands;
using Carbon.Application.Social.State;

namespace Carbon.Application.Chat;

/// <summary>
/// The players online as chat sees them (ADR-058), by connection and by name. Concurrent: any thread reads and writes it,
/// and each member's moderation is locked on its own.
/// </summary>
public sealed class ChatRoster : IOnlinePlayerRoster
{
    private readonly ConcurrentDictionary<ulong, ChatMember> _byConnection = new();
    private readonly ConcurrentDictionary<string, ChatMember> _byName = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the number of players online.</summary>
    internal int Count => _byConnection.Count;

    /// <summary>Gets every member by connection.</summary>
    internal IEnumerable<KeyValuePair<ulong, ChatMember>> Members => _byConnection;

    internal bool TryGet(ulong connectionId, [NotNullWhen(true)] out ChatMember? member) => _byConnection.TryGetValue(connectionId, out member);

    /// <summary>Finds a member by a name that is already clean.</summary>
    internal bool TryGetByName(string name, [NotNullWhen(true)] out ChatMember? member) => _byName.TryGetValue(name, out member);

    /// <summary>Finds a member by a name as somebody typed it.</summary>
    internal bool TryFind(string? name, [NotNullWhen(true)] out ChatMember? member)
    {
        string cleaned = SocialState.ShortName(name);
        member = null;
        return cleaned.Length > 0 && _byName.TryGetValue(cleaned, out member);
    }

    internal void Add(ChatMember member)
    {
        _byConnection[member.ConnectionId] = member;
        _byName[member.Name] = member;
    }

    internal bool TryRemove(ulong connectionId, [NotNullWhen(true)] out ChatMember? member)
    {
        if (!_byConnection.TryRemove(connectionId, out member))
        {
            return false;
        }

        _ = _byName.TryRemove(new KeyValuePair<string, ChatMember>(member.Name, member));
        return true;
    }

    /// <inheritdoc/>
    public void CollectOnlinePlayers(List<OnlinePlayerEntry> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        foreach (KeyValuePair<ulong, ChatMember> kvp in _byConnection)
        {
            ChatMember member = kvp.Value;
            output.Add(new OnlinePlayerEntry(member.ConnectionId, member.CharacterId, member.Name));
        }
    }

    /// <inheritdoc/>
    public bool TryFindOnlinePlayer(string name, out OnlinePlayerEntry player)
    {
        if (this.TryFind(name, out ChatMember? member))
        {
            player = new OnlinePlayerEntry(member.ConnectionId, member.CharacterId, member.Name);
            return true;
        }

        player = default;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGetCharacterName(ulong connectionId, out string characterName)
    {
        if (_byConnection.TryGetValue(connectionId, out ChatMember? member))
        {
            characterName = member.Name;
            return true;
        }

        characterName = string.Empty;
        return false;
    }
}
