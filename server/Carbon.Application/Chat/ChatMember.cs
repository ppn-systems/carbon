// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Chat.Moderation;

namespace Carbon.Application.Chat;

/// <summary>One online player as chat sees them (ADR-058): identity, and the character's <see cref="ChatModeration"/>.</summary>
internal sealed class ChatMember(ulong connectionId, Guid characterId, string name, ulong networkId, ChatModeration moderation)
{
    public ulong ConnectionId { get; } = connectionId;

    public Guid CharacterId { get; } = characterId;

    public string Name { get; } = name;

    public ulong NetworkId { get; set; } = networkId;

    public ChatModeration Moderation { get; } = moderation;

    /// <summary>Gets whether this member blocked <paramref name="name"/>.</summary>
    public bool IsBlocking(string name) => this.Moderation.IsBlocking(name);
}
