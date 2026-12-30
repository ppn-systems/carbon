// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Social.Vault;

namespace Carbon.Application.Social.Vault;

/// <summary>The vault of a server that keeps none: nothing is answered.</summary>
internal sealed class NoGuildVault : IGuildVaultService
{
    public ValueTask OpenAsync(ulong connectionId) => ValueTask.CompletedTask;

    public ValueTask DepositAsync(ulong connectionId, int bagSlot, int vaultSlot, ushort quantity, ushort expectedItemId) =>
        ValueTask.CompletedTask;

    public ValueTask WithdrawAsync(ulong connectionId, int vaultSlot, int bagSlot, ushort quantity, ushort expectedItemId) =>
        ValueTask.CompletedTask;

    public ValueTask DonateAsync(ulong connectionId, long gold) => ValueTask.CompletedTask;
}
