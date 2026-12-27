// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Fishing.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Fishing;

/// <summary>Fishing packets (ADR-083).</summary>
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
    [PacketOpcode(AdventureOpCode.FishingCast)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleFishingCastAsync(IPacketContext<FishingCast> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.FishingCast, (connId, req) =>
            _fishing.Resolve(connId).SubmitFishingCastAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x6082</c>. Reels in the running cast (ADR-083).</summary>
    [PacketOpcode(AdventureOpCode.FishingReel)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleFishingReelAsync(IPacketContext<FishingReel> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.FishingReel, (connId, _) =>
            _fishing.Resolve(connId).SubmitFishingReelAsync(connId));
}
