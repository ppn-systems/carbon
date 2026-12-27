// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.GuildVault.C2S;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Social;

/// <summary>Guild vault packets (ADR-085). The reply follows once the outcome is saved.</summary>
[PacketHandler("Carbon.Social.GuildVault")]
public sealed class GuildVaultHandlers
{
    /// <summary>The verbs of the vault share one budget (ADR-191 D8).</summary>
    private const string Budget = "social:guild-vault";

    private readonly ISocialService _social;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="GuildVaultHandlers"/> class.</summary>
    /// <param name="social">Friends and guilds.</param>
    /// <param name="transports">Resolves the logical connection of a packet.</param>
    public GuildVaultHandlers(ISocialService social, ISessionTransportRegistry transports)
    {
        _social = social ?? throw new ArgumentNullException(nameof(social));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x70E2</c>. Opens the vault.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.OpenGuildVault)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleOpenGuildVaultAsync(IPacketContext<OpenGuildVault> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Vault.OpenAsync(_transports.ResolveLogicalConnectionId(context.Connection));
    }

    /// <summary>Opcode <c>0x70E4</c>. Puts a bag stack in.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.DepositInGuildVault)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleDepositInGuildVaultAsync(IPacketContext<DepositInGuildVault> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        DepositInGuildVault p = context.Packet;
        int vaultSlot = p.VaultSlot == DepositInGuildVault.AnyVaultSlot ? StackTransfer.AnySlot : p.VaultSlot;
        return _social.Vault.DepositAsync(
            _transports.ResolveLogicalConnectionId(context.Connection), p.BagSlot, vaultSlot, p.Quantity, p.ExpectedItemId);
    }

    /// <summary>Opcode <c>0x70E6</c>. Takes a vault stack out.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.WithdrawFromGuildVault)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleWithdrawFromGuildVaultAsync(IPacketContext<WithdrawFromGuildVault> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        WithdrawFromGuildVault p = context.Packet;
        int bagSlot = p.BagSlot == WithdrawFromGuildVault.AnyBagSlot ? StackTransfer.AnySlot : p.BagSlot;
        return _social.Vault.WithdrawAsync(
            _transports.ResolveLogicalConnectionId(context.Connection), p.VaultSlot, bagSlot, p.Quantity, p.ExpectedItemId);
    }

    /// <summary>Opcode <c>0x70E8</c>. Gives gold to the guild.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.DonateToGuild)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleDonateToGuildAsync(IPacketContext<DonateToGuild> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Vault.DonateAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.Gold);
    }
}
