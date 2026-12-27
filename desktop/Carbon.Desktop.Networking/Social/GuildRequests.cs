// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Guilds.C2S;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Session;

namespace Carbon.Desktop.Networking.Social;

/// <summary>Sends what the player asks about a guild (ADR-060, ADR-066).</summary>
/// <param name="outbox">Where it sends from.</param>
internal sealed class GuildRequests(PacketOutbox outbox) : IGuildRequests
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));

    /// <inheritdoc/>
    public bool TryFound(string guildName, string guildTag)
    {
        ArgumentNullException.ThrowIfNull(guildName);
        ArgumentNullException.ThrowIfNull(guildTag);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<FoundGuild>(session, p =>
        {
            p.GuildName = guildName;
            p.GuildTag = guildTag.Trim();
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryInvite(string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<InviteToGuild>(session, p => p.TargetName = targetName.Trim());
        return true;
    }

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

    /// <inheritdoc/>
    public bool TrySetNotice(string notice)
    {
        ArgumentNullException.ThrowIfNull(notice);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<SetGuildNotice>(session, p => p.Notice = notice);
        return true;
    }

    /// <inheritdoc/>
    public bool TryApply(string guildTag)
    {
        ArgumentNullException.ThrowIfNull(guildTag);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<ApplyToGuild>(session, p => p.GuildTag = guildTag.Trim());
        return true;
    }

    /// <inheritdoc/>
    public bool TryCancelApplication(string guildTag)
    {
        ArgumentNullException.ThrowIfNull(guildTag);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<CancelGuildApplication>(session, p => p.GuildTag = guildTag.Trim());
        return true;
    }

    /// <inheritdoc/>
    public bool TryAcceptApplication(string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<AcceptGuildApplication>(session, p => p.TargetName = targetName.Trim());
        return true;
    }

    /// <inheritdoc/>
    public bool TryDeclineApplication(string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<DeclineGuildApplication>(session, p => p.TargetName = targetName.Trim());
        return true;
    }
}
