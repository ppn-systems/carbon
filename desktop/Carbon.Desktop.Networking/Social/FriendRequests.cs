// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Friends.C2S;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Core.Transport;

namespace Carbon.Desktop.Networking.Social;

/// <summary>Sends what the player asks about friends (ADR-060).</summary>
/// <param name="outbox">Where it sends from.</param>
internal sealed class FriendRequests(PacketOutbox outbox) : IFriendRequests
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));

    /// <inheritdoc/>
    public bool TryRequest(string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName) || _outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<RequestFriend>(session, p => p.TargetName = targetName.Trim());
        return true;
    }

    /// <inheritdoc/>
    public bool TryRemove(string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName) || _outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<RemoveFriend>(session, p => p.TargetName = targetName.Trim());
        return true;
    }
}
