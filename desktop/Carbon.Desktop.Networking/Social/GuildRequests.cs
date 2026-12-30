// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Guilds.C2S;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Core.Transport;

namespace Carbon.Desktop.Networking.Social;

/// <summary>Sends what the player asks to found and run a guild (ADR-060).</summary>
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
}
