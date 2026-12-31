// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Players;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Growth.C2S;
using Carbon.Contracts.Entities.Skills.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.World.Player;

/// <summary>Character growth packets.</summary>
[PacketHandler("Carbon.Progression")]
public sealed class ProgressionHandlers
{
    private const string TrainingBudget = "entities:skill-training";

    private readonly IConnectionPort<IWorldProgressionService> _progression;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="ProgressionHandlers"/> class.</summary>
    public ProgressionHandlers(IConnectionPort<IWorldProgressionService> progression, ISessionTransportRegistry transports)
    {
        _progression = progression ?? throw new ArgumentNullException(nameof(progression));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x40A0</c>. Allocates an unspent attribute or skill mastery point.</summary>
    [PacketOpcode(EntityOpCode.AllocatePoint)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleAllocatePointAsync(IPacketContext<AllocatePoint> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.AllocatePoint, _progression, static (progression, connId, req) =>
            progression.Resolve(connId).SubmitAllocateCharacterPointAsync(connId, req.Kind, req.TargetId, req.Amount));

    /// <summary>Opcode <c>0x4060</c>. Assigns or clears one of the 9 active HUD skill slots (ADR-048).</summary>
    [PacketOpcode(EntityOpCode.EquipSkill)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleEquipSkillAsync(IPacketContext<EquipSkill> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.EquipSkill, _progression, static (progression, connId, req) =>
            progression.Resolve(connId).SubmitEquipSkillAsync(connId, req.SlotIndex, req.SkillId));

    /// <summary>Opcode <c>0x40A6</c>. Starts timed skill training at a Skill Master NPC (ADR-080).</summary>
    [PacketOpcode(EntityOpCode.StartSkillTraining)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = TrainingBudget)]
    public ValueTask HandleStartSkillTrainingAsync(IPacketContext<StartSkillTraining> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.StartSkillTraining, _progression, static (progression, connId, req) =>
            progression.Resolve(connId).SubmitStartSkillTrainingAsync(connId, req.NpcNetworkId, req.SkillId));

    /// <summary>Opcode <c>0x40AA</c>. Finishes the running training for Diamonds (ADR-080).</summary>
    [PacketOpcode(EntityOpCode.SkipSkillTraining)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = TrainingBudget)]
    public ValueTask HandleSkipSkillTrainingAsync(IPacketContext<SkipSkillTraining> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.SkipSkillTraining, _progression, static (progression, connId, req) =>
            progression.Resolve(connId).SubmitSkipSkillTrainingAsync(connId, req.NpcNetworkId));

    /// <summary>Opcode <c>0x40AC</c>. Cancels the running training (ADR-080).</summary>
    [PacketOpcode(EntityOpCode.CancelSkillTraining)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = TrainingBudget)]
    public ValueTask HandleCancelSkillTrainingAsync(IPacketContext<CancelSkillTraining> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.CancelSkillTraining, _progression, static (progression, connId, req) =>
            progression.Resolve(connId).SubmitCancelSkillTrainingAsync(connId, req.NpcNetworkId));

    /// <summary>Opcode <c>0x40A4</c>. Consumes one attribute-reset elixir from the backpack and refunds 100% of spent Potential (ADR-081).</summary>
    [PacketOpcode(EntityOpCode.ResetAttributes)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public ValueTask HandleResetAttributesAsync(IPacketContext<ResetAttributes> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.ResetAttributes, _progression, static (progression, connId, _) =>
            progression.Resolve(connId).SubmitCharacterRespecAsync(connId));
}
