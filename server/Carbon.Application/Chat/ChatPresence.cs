// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World;
using Carbon.Application.Chat.Moderation;

namespace Carbon.Application.Chat;

/// <summary>Puts players who enter the world on the chat roster and takes off those who leave (ADR-058).</summary>
public sealed class ChatPresence : IPlayerPresenceObserver
{
    private readonly ChatRoster _roster;
    private readonly ChatModerationBook _moderation;
    private readonly BlockedListPublisher _publisher;
    private readonly IChatOutboundSink _sink;
    private readonly ushort _worldFee;
    private readonly ChatEvidenceLog? _evidence;

    internal ChatPresence(
        ChatRoster roster, ChatModerationBook moderation, BlockedListPublisher publisher, IChatOutboundSink sink, int worldFee, ChatEvidenceLog? evidence)
    {
        _roster = roster;
        _moderation = moderation;
        _publisher = publisher;
        _sink = sink;
        _worldFee = (ushort)worldFee;
        _evidence = evidence;
    }

    /// <inheritdoc/>
    public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power = 100UL, byte classId = 255)
    {
        ArgumentException.ThrowIfNullOrEmpty(characterName);
        if (_roster.TryGet(connectionId, out ChatMember? existing) && existing.CharacterId == characterId)
        {
            existing.NetworkId = networkId;
            return;
        }

        this.OnPlayerLeft(connectionId);
        _sink.SendChatSettingsChangedEvent(connectionId, _worldFee);
        ChatModeration moderation = _moderation.Open(characterId);
        ChatMember member = new(connectionId, characterId, characterName, networkId, moderation);
        _evidence?.Entered(connectionId, characterId, characterName);
        _roster.Add(member);
        if (moderation.IsLoaded)
        {
            _publisher.Publish(member);
        }
    }

    /// <inheritdoc/>
    public void OnPlayerLevelChanged(ulong connectionId, Guid characterId, ulong power)
    {
        // Chat roster does not display character levels.
    }

    /// <inheritdoc/>
    public void OnPlayerLeft(ulong connectionId)
    {
        if (_roster.TryRemove(connectionId, out ChatMember? member))
        {
            _moderation.Close(member.Moderation);
        }

        _evidence?.Left(connectionId);
    }
}
