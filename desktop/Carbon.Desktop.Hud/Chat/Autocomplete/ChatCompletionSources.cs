// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>
/// What the session knows that a command can name: visible players and the codes of the synced catalogs, gathered
/// without allocating per frame (ADR-065).
/// </summary>
internal sealed class ChatCompletionSources(
    ICharacterProfile? profile = null,
    IWorldTerrainView? terrain = null,
    IWorldInventoryView? inventory = null,
    IWorldCombatView? combat = null)
{
    private const int MaxChatPlayers = 64;

    private readonly List<string> _chatPlayers = new(16);
    private readonly List<string> _mergedPlayers = new(32);
    private readonly List<string> _scratchPlayers = new(32);
    private readonly List<string> _itemCodes = new(64);
    private readonly List<string> _enchantmentCodes = new(32);
    private readonly List<string> _statusEffectKeys = new(16);

    private ItemCatalog? _itemCatalog;
    private EnchantmentCatalog? _enchantmentCatalog;
    private StatusEffectCatalog? _statusEffectCatalog;
    private IReadOnlyList<string> _monsterIds = [];
    private IReadOnlyList<string> _worldIds = [];

    /// <summary>Gets a number that changes when any list does.</summary>
    public int Version { get; private set; }

    /// <summary>Gets the lists as they are now.</summary>
    public CommandCompletionContext Context => new(
        _mergedPlayers, _itemCodes, _statusEffectKeys, _enchantmentCodes, _monsterIds, _worldIds);

    /// <summary>
    /// Reads the catalogs and the players: the local character, those in view, online friends and guild members, and
    /// chat senders.
    /// </summary>
    public void Sync(ISocialSession? social)
    {
        bool dirty = false;

        ItemCatalog? itemCatalog = inventory?.Items?.Rules?.ItemCatalog;
        if (!ReferenceEquals(itemCatalog, _itemCatalog))
        {
            _itemCatalog = itemCatalog;
            _itemCodes.Clear();
            if (itemCatalog is not null)
            {
                CommandArgumentCatalog.CollectItemCodes(itemCatalog, _itemCodes);
            }

            dirty = true;
        }

        EnchantmentCatalog? enchantments = inventory?.Items?.Rules?.Enchantments;
        if (!ReferenceEquals(enchantments, _enchantmentCatalog))
        {
            _enchantmentCatalog = enchantments;
            _enchantmentCodes.Clear();
            if (enchantments is not null)
            {
                CommandArgumentCatalog.CollectEnchantmentCodes(enchantments, _enchantmentCodes);
            }

            dirty = true;
        }

        StatusEffectCatalog? statusEffects = combat?.StatusEffectDefinitions;
        if (!ReferenceEquals(statusEffects, _statusEffectCatalog))
        {
            _statusEffectCatalog = statusEffects;
            _statusEffectKeys.Clear();
            if (statusEffects is not null)
            {
                CommandArgumentCatalog.CollectStatusEffectKeys(statusEffects, _statusEffectKeys);
            }

            dirty = true;
        }

        IReadOnlyList<string> monsterIds = combat?.MonsterIds ?? [];
        if (!ReferenceEquals(monsterIds, _monsterIds))
        {
            _monsterIds = monsterIds;
            dirty = true;
        }

        IReadOnlyList<string> worldIds = terrain?.KnownWorldIds ?? [];
        if (!ReferenceEquals(worldIds, _worldIds))
        {
            _worldIds = worldIds;
            dirty = true;
        }

        if (this.SyncPlayers(social) || dirty)
        {
            this.Version++;
        }
    }

    /// <summary>Records a player seen in chat.</summary>
    public void RecordKnownPlayer(string senderName)
    {
        if (!IsPlayerName(senderName) || !AddUnique(_chatPlayers, senderName))
        {
            return;
        }

        if (_chatPlayers.Count > MaxChatPlayers)
        {
            _chatPlayers.RemoveAt(0);
        }

        if (AddUnique(_mergedPlayers, senderName))
        {
            this.Version++;
        }
    }

    private bool SyncPlayers(ISocialSession? social)
    {
        _scratchPlayers.Clear();
        _ = AddUnique(_scratchPlayers, profile?.ActiveCharacterName);
        if (terrain?.RemoteEntities is { } remote)
        {
            for (int i = 0; i < remote.Count; i++)
            {
                if (remote[i].Kind == EntityKind.Player)
                {
                    _ = AddUnique(_scratchPlayers, remote[i].Name);
                }
            }
        }

        if (social?.Snapshot is { } snapshot)
        {
            if (snapshot.Friends is { } friends)
            {
                for (int i = 0; i < friends.Count; i++)
                {
                    if (friends[i].Online)
                    {
                        _ = AddUnique(_scratchPlayers, friends[i].Name);
                    }
                }
            }

            if (snapshot.Members is { } members)
            {
                for (int i = 0; i < members.Count; i++)
                {
                    if (members[i].Online)
                    {
                        _ = AddUnique(_scratchPlayers, members[i].Name);
                    }
                }
            }
        }

        for (int i = 0; i < _chatPlayers.Count; i++)
        {
            _ = AddUnique(_scratchPlayers, _chatPlayers[i]);
        }

        if (AreSame(_mergedPlayers, _scratchPlayers))
        {
            return false;
        }

        _mergedPlayers.Clear();
        for (int i = 0; i < _scratchPlayers.Count; i++)
        {
            _mergedPlayers.Add(_scratchPlayers[i]);
        }

        return true;
    }

    // A sender in brackets, such as [System], is no player.
    private static bool IsPlayerName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        ReadOnlySpan<char> trimmed = name.AsSpan().Trim();
        return !(trimmed[0] == '[' && trimmed[^1] == ']');
    }

    private static bool AddUnique(List<string> destination, string? name)
    {
        if (!IsPlayerName(name))
        {
            return false;
        }

        for (int i = 0; i < destination.Count; i++)
        {
            if (string.Equals(destination[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        destination.Add(name!);
        return true;
    }

    private static bool AreSame(List<string> a, List<string> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }

        for (int i = 0; i < a.Count; i++)
        {
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
