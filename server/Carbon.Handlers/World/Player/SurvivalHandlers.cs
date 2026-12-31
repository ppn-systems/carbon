// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World.Players;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Death.C2S;
using Carbon.Contracts.Entities.Vitals.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.World.Player;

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

    /// <summary>Opcode <c>0x4080</c>. Starts resting (bed sleep or sitting) or stands the player up (ADR-018).</summary>
    [PacketOpcode(EntityOpCode.SetResting)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleSetRestingAsync(IPacketContext<SetResting> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.SetResting, _survival, static (survival, connId, req) =>
            survival.SubmitSetRestingAsync(connId, req.Rest));

    /// <summary>Opcode <c>0x40C0</c>. A dead player asks to respawn at the sanctuary (ADR-031).</summary>
    [PacketOpcode(EntityOpCode.RespawnCharacter)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleRespawnCharacterAsync(IPacketContext<RespawnCharacter> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.RespawnCharacter, _survival, static (survival, connId, req) =>
            survival.SubmitRespawnAsync(connId, req.Mode));
}
