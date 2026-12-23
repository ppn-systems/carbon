// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;

namespace Carbon.Application.World;

// The guild vault (ADR-085): the rules live in GuildVaultWorldService.
public sealed partial class AuthoritativeWorld : IGuildVaultWorld
{
    /// <inheritdoc/>
    public ValueTask PrepareVaultAsync(GuildVaultTicket ticket)
    {
        System.ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _guildVault.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteVaultAsync(GuildVaultTicket ticket, bool committed) => _guildVault.CompleteAsync(ticket, committed);
}
