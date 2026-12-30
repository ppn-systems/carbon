// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce.Forge;
using Carbon.Abstractions.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Forge.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Items.Forge;

/// <summary>Enhancing one item at the forge, and repairing it.</summary>
[PacketHandler("Carbon.Forge")]
public sealed class ForgeHandlers
{
    private readonly IConnectionPort<IWorldForgeService> _forge;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="ForgeHandlers"/> class.</summary>
    public ForgeHandlers(IConnectionPort<IWorldForgeService> forge, ISessionTransportRegistry transports)
    {
        _forge = forge ?? throw new ArgumentNullException(nameof(forge));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x50A0</c>. Queues a series of forge enhancement attempts and answers with <see cref="UpgradeInventoryItemReply"/> (ADR-197).</summary>
    [PacketOpcode(ItemOpCode.UpgradeInventoryItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleUpgradeInventoryItemAsync(IPacketContext<UpgradeInventoryItem> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ushort slotIndex = context.Packet.SlotIndex;
        ForgeSeriesOutcome series = await _forge.Resolve(connectionId).SubmitUpgradeInventoryItemAsync(connectionId,
            slotIndex,
            context.Packet.ProtectionItemId,
            context.Packet.Attempts).ConfigureAwait(false);

        using PacketScope<UpgradeInventoryItemReply> lease = PacketFactory<UpgradeInventoryItemReply>.Acquire();
        UpgradeInventoryItemReply reply = lease.Value;
        ForgeReplies.Fill(reply, series.Status, series.Report);
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x50A2</c>. Queues repairing one item for materials and answers with <see cref="RepairItemReply"/> (ADR-028).</summary>
    [PacketOpcode(ItemOpCode.RepairItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleRepairItemAsync(IPacketContext<RepairItem> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        RepairItem request = context.Packet;
        ushort slotIndex = request.SlotIndex;
        WorldMutationOutcome outcome = await _forge.Resolve(connectionId).SubmitRepairItemAsync(connectionId,
            slotIndex,
            request.ExpectedItemId,
            request.Steps,
            request.Venue).ConfigureAwait(false);

        RepairReceipt receipt = RepairReceipt.Unpack(outcome.Revision);
        using PacketScope<RepairItemReply> lease = PacketFactory<RepairItemReply>.Acquire();
        RepairItemReply reply = lease.Value;
        reply.Status = outcome.Status;
        reply.Error = outcome.Status == OpStatus.Ok ? RepairError.None : receipt.Error;
        reply.SlotIndex = slotIndex;
        reply.Steps = receipt.Steps;
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }
}
