// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Growth.C2S;
using Carbon.Contracts.Entities.Skills.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Carbon.Abstractions.Session;

namespace Carbon.Handlers.Progression;

/// <summary>Character growth packets.</summary>
[PacketHandler("Carbon.Progression")]
public sealed class ProgressionHandlers
{
    private readonly IConnectionPort<IWorldProgressionService> _progression;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="ProgressionHandlers"/> class.</summary>
    public ProgressionHandlers(IConnectionPort<IWorldProgressionService> progression, ISessionTransportRegistry transports)
    {
        _progression = progression ?? throw new ArgumentNullException(nameof(progression));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x40A0</c>. Allocates an unspent attribute or skill mastery point.</summary>
    [PacketOpcode(EntityOpCode.AllocateCharacterPoint)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleAllocatePointAsync(IPacketContext<EntityAllocatePoint> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.AllocateCharacterPoint, (connId, req) =>
            _progression.Resolve(connId).SubmitAllocateCharacterPointAsync(connId, req.Kind, req.TargetId, req.Amount));

    /// <summary>Opcode <c>0x4060</c>. Assigns or clears one of the 9 active HUD skill slots (ADR-048).</summary>
    [PacketOpcode(EntityOpCode.EquipSkill)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleEquipSkillAsync(IPacketContext<EntityEquipSkill> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.EquipSkill, (connId, req) =>
            _progression.Resolve(connId).SubmitEquipSkillAsync(connId, req.SlotIndex, req.SkillId));

    /// <summary>Opcode <c>0x40A2</c>. Starts, skips with Diamonds, or cancels timed skill training at a Skill Master NPC (ADR-080).</summary>
    [PacketOpcode(EntityOpCode.SkillTrainingRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleSkillTrainingAsync(IPacketContext<SkillTrainingRequest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.SkillTrainingRequest, (connId, req) =>
            _progression.Resolve(connId).SubmitSkillTrainingAsync(connId, req.NpcNetworkId, req.SkillId, req.Operation));

    /// <summary>Opcode <c>0x40A4</c>. Consumes one attribute-reset elixir from the backpack and refunds 100% of spent Potential (ADR-081).</summary>
    [PacketOpcode(EntityOpCode.CharacterRespecRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public ValueTask HandleCharacterRespecRequestAsync(IPacketContext<CharacterRespecRequest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.CharacterRespecRequest, (connId, _) =>
            _progression.Resolve(connId).SubmitCharacterRespecAsync(connId));
}
