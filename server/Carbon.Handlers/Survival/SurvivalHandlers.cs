// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Death.C2S;
using Carbon.Contracts.Entities.Vitals.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Carbon.Abstractions.Session;

namespace Carbon.Handlers.Survival;

/// <summary>Resting and respawn packets.</summary>
[PacketHandler("Carbon.Survival")]
public sealed class SurvivalHandlers
{
    private readonly IWorldSurvivalService _survival;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="SurvivalHandlers"/> class.</summary>
    public SurvivalHandlers(IWorldSurvivalService survival, ISessionTransportRegistry transports)
    {
        _survival = survival ?? throw new ArgumentNullException(nameof(survival));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x1205</c>. Starts resting (bed sleep or sitting) or stands the player up (ADR-018).</summary>
    [PacketOpcode(EntityOpCode.RestRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleRestRequestAsync(IPacketContext<EntityRestRequest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.RestRequest, (connId, req) =>
            _survival.SubmitSetRestingAsync(connId, req.Rest));

    /// <summary>Opcode <c>0x1207</c>. A dead player asks to respawn at the sanctuary (ADR-031).</summary>
    [PacketOpcode(EntityOpCode.RespawnRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleRespawnRequestAsync(IPacketContext<RespawnRequest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.RespawnRequest, (connId, req) =>
            _survival.SubmitRespawnAsync(connId, req.Mode));
}
