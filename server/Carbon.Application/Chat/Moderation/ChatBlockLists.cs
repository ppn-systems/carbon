// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Application.Chat.Notices;
using Carbon.Application.Social.State;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Chat.Moderation;

/// <summary>Each player's block list (ADR-058): what other features ask, and what the player changes.</summary>
public sealed class ChatBlockLists : IChatBlockList, IChatBlockRequests
{
    private readonly ChatRoster _roster;
    private readonly ChatModerationBook _moderation;
    private readonly BlockedListPublisher _publisher;
    private readonly SystemNotices _notices;

    internal ChatBlockLists(ChatRoster roster, ChatModerationBook moderation, BlockedListPublisher publisher, SystemNotices notices)
    {
        _roster = roster;
        _moderation = moderation;
        _publisher = publisher;
        _notices = notices;
    }

    /// <inheritdoc/>
    public bool IsBlocking(ulong connectionId, string name) =>
        _roster.TryGet(connectionId, out ChatMember? member) && member.IsBlocking(name);

    /// <inheritdoc/>
    public ValueTask SetBlockedAsync(ulong connectionId, string? targetName, bool block)
    {
        if (!_roster.TryGet(connectionId, out ChatMember? member))
        {
            return ValueTask.CompletedTask;
        }

        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            _notices.Tell(member, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName));
            return ValueTask.CompletedTask;
        }

        if (string.Equals(name, member.Name, StringComparison.OrdinalIgnoreCase))
        {
            _notices.Tell(member, SystemNoticeKind.MessageRejected);
            return ValueTask.CompletedTask;
        }

        bool changed = false;
        if (!block)
        {
            changed = member.Moderation.Unblock(name);
        }
        else if (_roster.TryGetByName(name, out ChatMember? online))
        {
            // Only players who exist can be blocked: an online name, or one already on the list.
            name = online.Name;
            changed = member.Moderation.Block(name);
        }

        if (block && !changed && !member.IsBlocking(name))
        {
            _notices.Tell(member, SystemNoticeKind.PlayerNotFound, name);
            return ValueTask.CompletedTask;
        }

        _notices.Tell(member, block ? SystemNoticeKind.Blocked : SystemNoticeKind.Unblocked, name);
        if (!changed)
        {
            return ValueTask.CompletedTask;
        }

        _publisher.Publish(member);
        return new ValueTask(_moderation.SaveAsync(member.Moderation));
    }
}
