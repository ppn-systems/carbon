// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Vault;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Economy.Vault;

namespace Carbon.Application.Social.Vault;

/// <summary>What players are told about the guild vault (ADR-085).</summary>
internal sealed class VaultMessages(ISocialOutboundSink sink)
{
    public void Refuse(ulong connectionId, GuildVaultAction action, GuildVaultResult result) =>
        sink.SendGuildVaultChangedEvent(connectionId, new GuildVaultView(result, action, 0, 0, 0L, 0L, 0L, 0, []));

    public void SendStatus(ulong connectionId, GuildVaultAction action, GuildVaultResult result, VaultShown vault) =>
        sink.SendGuildVaultChangedEvent(
            connectionId,
            new GuildVaultView(
                result,
                action,
                vault.Progress.Level,
                vault.Slots is null ? (byte)0 : vault.Progress.Slots,
                vault.Donated,
                vault.Progress.LevelGold,
                vault.Progress.NextLevelGold,
                vault.WithdrawalsLeft,
                vault.Slots ?? []));

    public void SendLog(ulong connectionId, IReadOnlyList<GuildVaultLogEntry>? lines)
    {
        if (lines is not null)
        {
            sink.SendGuildVaultLogChangedEvent(connectionId, lines);
        }
    }
}
