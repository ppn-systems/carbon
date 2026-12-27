// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Economy.Gems;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Items;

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

    /// <summary>Sets a gem into a socket.</summary>
    [PacketOpcode(ItemOpCode.SetGem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleSetGemAsync(IPacketContext<SetGem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.SetGem, (connId, req) =>
            _forge.Resolve(connId).SubmitSocketItemAsync(connId, SocketAction.Insert, req.SlotIndex, req.SocketIndex, req.GemSlotIndex));

    /// <summary>Takes a gem out.</summary>
    [PacketOpcode(ItemOpCode.RemoveGem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleRemoveGemAsync(IPacketContext<RemoveGem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.RemoveGem, (connId, req) =>
            _forge.Resolve(connId).SubmitSocketItemAsync(connId, SocketAction.Remove, req.SlotIndex, req.SocketIndex, 0));

    /// <summary>Cuts a rough gem.</summary>
    [PacketOpcode(ItemOpCode.CutGem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleCutGemAsync(IPacketContext<CutGem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.CutGem, (connId, req) =>
            _forge.Resolve(connId).SubmitSocketItemAsync(connId, SocketAction.Cut, req.SlotIndex, 0, 0));

    /// <summary>Combines gems.</summary>
    [PacketOpcode(ItemOpCode.CombineGems)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleCombineGemsAsync(IPacketContext<CombineGems> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.CombineGems, (connId, req) =>
            _forge.Resolve(connId).SubmitSocketItemAsync(connId, SocketAction.Combine, req.SlotIndex, 0, 0));
}
