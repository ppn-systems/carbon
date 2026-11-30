// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.C2S;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Entities;

/// <summary>
/// Hot-path packet handlers enqueuing player movement and combat inputs onto the authoritative tick queue.
/// </summary>
[PacketHandler("Carbon.Entities")]
public sealed partial class EntityHandlers
{
    private readonly IWorldEntityCommandSink _world;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="EntityHandlers"/> class.</summary>
    /// <param name="world">World entity command sink.</param>
    /// <param name="transports">Session transport registry.</param>
    public EntityHandlers(IWorldEntityCommandSink world, ISessionTransportRegistry transports)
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
    public async ValueTask HandleAllocatePointAsync(IPacketContext<EntityAllocatePoint> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitAllocateCharacterPointAsync(
            connectionId,
            context.Packet.Kind,
            context.Packet.TargetId,
            context.Packet.Amount).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, EntityOpCode.AllocateCharacterPoint, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1205</c>. Starts resting (bed sleep or sitting) or stands the player up (ADR-018).</summary>
    [PacketOpcode(EntityOpCode.RestRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleRestRequestAsync(IPacketContext<EntityRestRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        bool rest = context.Packet.Rest;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitSetRestingAsync(connectionId, rest).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, EntityOpCode.RestRequest, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x1206</c>. Assigns or clears one of the 9 active HUD skill slots (ADR-048).</summary>
    [PacketOpcode(EntityOpCode.EquipSkill)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleEquipSkillAsync(IPacketContext<EntityEquipSkill> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitEquipSkillAsync(
            connectionId,
            context.Packet.SlotIndex,
            context.Packet.SkillId).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, EntityOpCode.EquipSkill, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x4079</c>. A dead player asks to respawn at the sanctuary (ADR-031).</summary>
    [PacketOpcode(ItemOpCode.RespawnRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleRespawnRequestAsync(IPacketContext<RespawnRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await _world.SubmitRespawnAsync(connectionId, context.Packet.Mode).ConfigureAwait(false);
        await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.RespawnRequest, ct).ConfigureAwait(false);
    }
}
