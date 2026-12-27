// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Economy.Enchanting;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Items;

/// <summary>Enchanting one item with a scroll at a forge (ADR-052).</summary>
[PacketHandler("Carbon.Enchanting")]
public sealed class EnchantHandlers
{
    private const string Budget = "items:enchanting";

    private readonly IConnectionPort<IWorldForgeService> _forge;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="EnchantHandlers"/> class.</summary>
    public EnchantHandlers(IConnectionPort<IWorldForgeService> forge, ISessionTransportRegistry transports)
    {
        _forge = forge ?? throw new ArgumentNullException(nameof(forge));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Adds a line.</summary>
    [PacketOpcode(ItemOpCode.EnchantItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleEnchantItemAsync(IPacketContext<EnchantItem> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        EnchantItem request = context.Packet;
        ushort slotIndex = request.SlotIndex;
        ValueTask<WorldMutationOutcome> asked = _forge.Resolve(connectionId).SubmitEnchantItemAsync(
            connectionId, slotIndex, request.ExpectedItemId, EnchantAction.Enchant, request.ScrollItemId, 0);
        return ReplyAsync(context.Sender, asked, slotIndex, context.CancellationToken);
    }

    /// <summary>Takes one line off.</summary>
    [PacketOpcode(ItemOpCode.CleanseEnchant)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleCleanseEnchantAsync(IPacketContext<CleanseEnchant> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        CleanseEnchant request = context.Packet;
        ushort slotIndex = request.SlotIndex;
        ValueTask<WorldMutationOutcome> asked = _forge.Resolve(connectionId).SubmitEnchantItemAsync(
            connectionId, slotIndex, request.ExpectedItemId, EnchantAction.Cleanse, request.ScrollItemId, request.LineIndex);
        return ReplyAsync(context.Sender, asked, slotIndex, context.CancellationToken);
    }

    /// <summary>Rolls one line again.</summary>
    [PacketOpcode(ItemOpCode.RerollEnchant)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleRerollEnchantAsync(IPacketContext<RerollEnchant> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        RerollEnchant request = context.Packet;
        ushort slotIndex = request.SlotIndex;
        ValueTask<WorldMutationOutcome> asked = _forge.Resolve(connectionId).SubmitEnchantItemAsync(
            connectionId, slotIndex, request.ExpectedItemId, EnchantAction.Reroll, request.ScrollItemId, request.LineIndex);
        return ReplyAsync(context.Sender, asked, slotIndex, context.CancellationToken);
    }

    // The reply carries the server-rolled line (ADR-052); the request only names the item, the scroll and the line.
    private static async ValueTask ReplyAsync(IPacketSender sender, ValueTask<WorldMutationOutcome> asked, ushort slotIndex, CancellationToken ct)
    {
        WorldMutationOutcome outcome = await asked.ConfigureAwait(false);
        EnchantReceipt receipt = EnchantReceipt.Unpack(outcome.Revision);
        bool ok = outcome.Status == OpStatus.Ok;
        using PacketScope<EnchantItemReply> lease = PacketFactory<EnchantItemReply>.Acquire();
        EnchantItemReply reply = lease.Value;
        reply.Status = outcome.Status;
        reply.Error = ok ? EnchantError.None : receipt.Error == EnchantError.None ? EnchantError.InvalidRequest : receipt.Error;
        reply.SlotIndex = slotIndex;
        reply.LineIndex = ok ? receipt.LineIndex : (byte)0;
        reply.EnchantId = ok ? receipt.EnchantId : (byte)0;
        reply.Rank = ok ? receipt.Rank : (byte)0;
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }
}
