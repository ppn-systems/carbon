// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Guilds.C2S;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Core.Transport;

namespace Carbon.Desktop.Networking.Social;

/// <summary>Sends what the player asks about applications (ADR-066).</summary>
/// <param name="outbox">Where it sends from.</param>
internal sealed class GuildApplicationRequests(PacketOutbox outbox) : IGuildApplicationRequests
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));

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
