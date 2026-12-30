// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Fishing.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Adventures;

/// <summary>Fishing packets (ADR-083, ADR-208).</summary>
[PacketHandler("Carbon.Fishing")]
public sealed class FishingHandlers
{
    private readonly IConnectionPort<IWorldFishingService> _fishing;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="FishingHandlers"/> class.</summary>
    public FishingHandlers(IConnectionPort<IWorldFishingService> fishing, ISessionTransportRegistry transports)
    {
        _fishing = fishing ?? throw new ArgumentNullException(nameof(fishing));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x6080</c>. Casts the held rod at a water tile (ADR-083).</summary>
    [PacketOpcode(AdventureOpCode.CastFishingRod)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleCastFishingRodAsync(IPacketContext<CastFishingRod> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.CastFishingRod, _fishing, static (fishing, connId, req) =>
            fishing.Resolve(connId).SubmitFishingCastAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x6082</c>. Reels in the running cast (ADR-083).</summary>
    [PacketOpcode(AdventureOpCode.ReelFishingLine)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleReelFishingLineAsync(IPacketContext<ReelFishingLine> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.ReelFishingLine, _fishing, static (fishing, connId, _) =>
            fishing.Resolve(connId).SubmitFishingReelAsync(connId));

    /// <summary>Opcode <c>0x6084</c>. The next steps of the contest on the line (ADR-208).</summary>
    [PacketOpcode(AdventureOpCode.PlayFishFight)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 20)]
    [PacketTimeout(5_000)]
    public ValueTask HandlePlayFishFightAsync(IPacketContext<PlayFishFight> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.PlayFishFight, _fishing, static (fishing, connId, req) =>
            fishing.Resolve(connId).SubmitFishFightAsync(connId, req.FirstStep, req.Count, req.Held));
}
