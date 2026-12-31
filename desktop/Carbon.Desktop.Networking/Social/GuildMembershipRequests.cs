// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Guilds.C2S;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Core.Transport;

namespace Carbon.Desktop.Networking.Social;

/// <summary>Sends what the player asks about members and ranks (ADR-060).</summary>
/// <param name="outbox">Where it sends from.</param>
internal sealed class GuildMembershipRequests(PacketOutbox outbox) : IGuildMembershipRequests
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));

    /// <inheritdoc/>
    public bool TryLeave()
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<LeaveGuild>(session, static _ => { });
        return true;
    }

    /// <inheritdoc/>
    public bool TryKick(string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<KickGuildMember>(session, p => p.TargetName = targetName.Trim());
        return true;
    }

    /// <inheritdoc/>
    public bool TryPromote(string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<PromoteGuildMember>(session, p => p.TargetName = targetName.Trim());
        return true;
    }

    /// <inheritdoc/>
    public bool TryDemote(string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<DemoteGuildMember>(session, p => p.TargetName = targetName.Trim());
        return true;
    }

    /// <inheritdoc/>
    public bool TryHandOverLead(string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<HandOverGuildLead>(session, p => p.TargetName = targetName.Trim());
        return true;
    }

    /// <inheritdoc/>
    public bool TryDisband()
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<DisbandGuild>(session, static _ => { });
        return true;
    }
}
