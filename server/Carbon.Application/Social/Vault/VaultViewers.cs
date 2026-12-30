// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Vault;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Economy.Vault;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Vault;

/// <summary>Who has the vault open, and what they are told when another member changes it.</summary>
internal sealed class VaultViewers(SocialState state, GuildSeats seats, VaultRecords records, VaultMessages messages)
{
    // Connections that opened the vault and get the changes others make. Guarded by the social gate.
    private readonly HashSet<ulong> _viewers = [];

    public void Add(ulong connectionId)
    {
        lock (state.Gate)
        {
            _ = _viewers.Add(connectionId);
        }
    }

    /// <summary>Tells the member who changed the vault, then everyone else of the guild who looks at it.</summary>
    public async Task PublishAsync(GuildSeat actor, GuildVaultAction action, VaultShown changed, GuildConfig config, long dayStartUnixMs)
    {
        Guid guildId = actor.Guild.Id;
        // The change is saved: no failure from here on may reach the actor as "nothing moved".
        VaultShown vault = changed with { Slots = await records.TryLoadSlotsAsync(guildId).ConfigureAwait(false) };
        IReadOnlyList<GuildVaultLogEntry>? log = await records.TryLoadLogAsync(guildId).ConfigureAwait(false);

        List<GuildSeat> others = this.CollectOthers(actor);
        messages.SendStatus(actor.Member.ConnectionId, action, GuildVaultResult.Ok, vault);
        messages.SendLog(actor.Member.ConnectionId, log);

        foreach (GuildSeat other in others)
        {
            int withdrawn = 0;
            if (!GuildPermissions.CanWithdrawWithoutLimits(other.Record.Rank))
            {
                // Each viewer is told on its own: a count that cannot be read leaves only that viewer without the news.
                try
                {
                    withdrawn = await records.CountWithdrawalsAsync(guildId, other.Member.CharacterId, dayStartUnixMs).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    records.Failed(guildId, ex);
                    continue;
                }
            }

            messages.SendStatus(
                other.Member.ConnectionId,
                GuildVaultAction.Open,
                GuildVaultResult.Ok,
                vault with { WithdrawalsLeft = GuildVaultRules.WithdrawalsLeft(config, other.Record.Rank, withdrawn) });
            messages.SendLog(other.Member.ConnectionId, log);
        }
    }

    private List<GuildSeat> CollectOthers(GuildSeat actor)
    {
        List<GuildSeat> others = [];
        lock (state.Gate)
        {
            _ = _viewers.RemoveWhere(connection => !state.ByConnection.ContainsKey(connection));
            foreach (ulong connection in _viewers)
            {
                if (connection != actor.Member.ConnectionId &&
                    seats.TryGetLocked(connection, out GuildSeat other) &&
                    other.Guild.Id == actor.Guild.Id)
                {
                    others.Add(other);
                }
            }
        }

        return others;
    }
}
