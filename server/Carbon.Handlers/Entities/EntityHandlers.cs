// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Carbon.Abstractions.Session;

namespace Carbon.Handlers.Entities;

/// <summary>
/// Hot-path packet handlers enqueuing player movement and combat inputs onto the authoritative tick queue.
/// </summary>
[PacketHandler("Carbon.Entities")]
public sealed partial class EntityHandlers
{
    private readonly IWorldEntityCommandService _world;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="EntityHandlers"/> class.</summary>
    /// <param name="world">World entity command sink.</param>
    /// <param name="transports">Session transport registry.</param>
    public EntityHandlers(IWorldEntityCommandService world, ISessionTransportRegistry transports)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x1201</c>. Enqueues client directional movement onto the next fixed world tick.</summary>
    [PacketOpcode(EntityOpCode.MoveInput)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketDelivery(DeliveryMethod.UnreliableSequenced, 1)]
    public ValueTask HandleMoveInputAsync(IPacketContext<EntityMoveInput> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        EntityMoveInput req = context.Packet;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        _world.EnqueueMoveInput(
            connectionId,
            req.ClientTick,
            new Vector2(req.DirectionX, req.DirectionY),
            req.Sprint,
            req.Jump);

        return ValueTask.CompletedTask;
    }

    /// <summary>Opcode <c>0x1202</c>. Validates and queues a combat attack input.</summary>
    [PacketOpcode(EntityOpCode.AttackInput)]
    [PacketPermission(PermissionLevel.USER)]
    public ValueTask HandleAttackInputAsync(IPacketContext<EntityAttackInput> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        EntityAttackInput req = context.Packet;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        OpStatus status = _world.EnqueueAttackInput(
            connectionId,
            req.TargetNetworkId,
            new Vector2(req.AimX, req.AimY),
            req.AbilitySlot);

        return req.SequenceId != 0
            ? PacketReplies.SendMutationAsync(context, status, EntityOpCode.AttackInput)
            : ValueTask.CompletedTask;
    }

    /// <summary>Opcode <c>0x1203</c>. Queues a ground loot pickup attempt.</summary>
    [PacketOpcode(EntityOpCode.PickupLoot)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandlePickupLootAsync(IPacketContext<EntityPickupLoot> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        OpStatus status = _world.EnqueuePickupLoot(connectionId, context.Packet.LootNetworkId);
        return PacketReplies.SendMutationAsync(context, status, EntityOpCode.PickupLoot);
    }

    /// <summary>Opcode <c>0x1204</c>. Allocates an unspent attribute or skill mastery point.</summary>
    [PacketOpcode(EntityOpCode.AllocateCharacterPoint)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleAllocatePointAsync(IPacketContext<EntityAllocatePoint> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.AllocateCharacterPoint, (connId, req) =>
            _world.SubmitAllocateCharacterPointAsync(connId, req.Kind, req.TargetId, req.Amount));

    /// <summary>Opcode <c>0x1205</c>. Starts resting (bed sleep or sitting) or stands the player up (ADR-018).</summary>
    [PacketOpcode(EntityOpCode.RestRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleRestRequestAsync(IPacketContext<EntityRestRequest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.RestRequest, (connId, req) =>
            _world.SubmitSetRestingAsync(connId, req.Rest));

    /// <summary>Opcode <c>0x1206</c>. Assigns or clears one of the 9 active HUD skill slots (ADR-048).</summary>
    [PacketOpcode(EntityOpCode.EquipSkill)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleEquipSkillAsync(IPacketContext<EntityEquipSkill> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.EquipSkill, (connId, req) =>
            _world.SubmitEquipSkillAsync(connId, req.SlotIndex, req.SkillId));

    /// <summary>Opcode <c>0x1209</c>. Starts, skips with Diamonds, or cancels timed skill training at a Skill Master NPC (ADR-080).</summary>
    [PacketOpcode(EntityOpCode.SkillTrainingRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleSkillTrainingAsync(IPacketContext<SkillTrainingRequest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.SkillTrainingRequest, (connId, req) =>
            _world.SubmitSkillTrainingAsync(connId, req.NpcNetworkId, req.SkillId, req.Operation));

    /// <summary>Opcode <c>0x1207</c>. A dead player asks to respawn at the sanctuary (ADR-031).</summary>
    [PacketOpcode(EntityOpCode.RespawnRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleRespawnRequestAsync(IPacketContext<RespawnRequest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.RespawnRequest, (connId, req) =>
            _world.SubmitRespawnAsync(connId, req.Mode));

    /// <summary>Opcode <c>0x1208</c>. Toggles Creative Mode flight / no-clip locomotion (ADR-078).</summary>
    [PacketOpcode(EntityOpCode.CreativeFlightRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleCreativeFlightRequestAsync(IPacketContext<CreativeFlightRequest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.CreativeFlightRequest, (connId, req) =>
            _world.SubmitCreativeFlightAsync(connId, req.IsFlying));

    /// <summary>Opcode <c>0x120A</c>. Consumes one attribute-reset elixir from the backpack and refunds 100% of spent Potential (ADR-081).</summary>
    [PacketOpcode(EntityOpCode.CharacterRespecRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public ValueTask HandleCharacterRespecRequestAsync(IPacketContext<CharacterRespecRequest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.CharacterRespecRequest, (connId, _) =>
            _world.SubmitCharacterRespecAsync(connId));
}
