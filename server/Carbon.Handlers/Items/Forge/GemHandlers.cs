// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce.Forge;
using Carbon.Abstractions.World.Players;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Handlers.Session;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Items.Forge;

/// <summary>Sockets and gems at a forge (ADR-093, ADR-099).</summary>
[PacketHandler("Carbon.Gems")]
public sealed class GemHandlers
{
    private const string Budget = "items:gems";

    private readonly IConnectionPort<IWorldForgeService> _forge;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="GemHandlers"/> class.</summary>
    public GemHandlers(IConnectionPort<IWorldForgeService> forge, ISessionTransportRegistry transports)
    {
        _forge = forge ?? throw new ArgumentNullException(nameof(forge));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Drills the next socket in a series of attempts and answers with <see cref="DrillSocketReply"/> (ADR-197).</summary>
    [PacketOpcode(ItemOpCode.DrillSocket)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleDrillSocketAsync(IPacketContext<DrillSocket> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ForgeDrillOutcome series = await _forge.Resolve(connectionId)
            .SubmitDrillSocketAsync(connectionId, context.Packet.SlotIndex, context.Packet.Attempts).ConfigureAwait(false);

        using PacketScope<DrillSocketReply> lease = PacketFactory<DrillSocketReply>.Acquire();
        DrillSocketReply reply = lease.Value;
        GemReplies.Fill(reply, series.Status, series.Report);
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }

    /// <summary>Sets a gem into a socket.</summary>
    [PacketOpcode(ItemOpCode.SetGem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleSetGemAsync(IPacketContext<SetGem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.SetGem, _forge, static (forge, connId, req) =>
            forge.Resolve(connId).SubmitSetGemAsync(connId, req.SlotIndex, req.SocketIndex, req.GemSlotIndex));

    /// <summary>Takes a gem out.</summary>
    [PacketOpcode(ItemOpCode.RemoveGem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleRemoveGemAsync(IPacketContext<RemoveGem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.RemoveGem, _forge, static (forge, connId, req) =>
            forge.Resolve(connId).SubmitRemoveGemAsync(connId, req.SlotIndex, req.SocketIndex));

    /// <summary>Cuts a rough gem.</summary>
    [PacketOpcode(ItemOpCode.CutGem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleCutGemAsync(IPacketContext<CutGem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.CutGem, _forge, static (forge, connId, req) =>
            forge.Resolve(connId).SubmitCutGemAsync(connId, req.SlotIndex));

    /// <summary>Combines gems.</summary>
    [PacketOpcode(ItemOpCode.CombineGems)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleCombineGemsAsync(IPacketContext<CombineGems> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.CombineGems, _forge, static (forge, connId, req) =>
            forge.Resolve(connId).SubmitCombineGemsAsync(connId, req.SlotIndex));

    /// <summary>Combines every gem of one kind that can be (ADR-226).</summary>
    [PacketOpcode(ItemOpCode.CombineAllGems)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleCombineAllGemsAsync(IPacketContext<CombineAllGems> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.CombineAllGems, _forge, static (forge, connId, req) =>
            forge.Resolve(connId).SubmitCombineAllGemsAsync(connId, (GemKind)req.Kind));
}
