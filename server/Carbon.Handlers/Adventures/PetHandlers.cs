// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Pets.C2S;
using Carbon.Creatures.Pets;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Adventures;

/// <summary>Pet packets (ADR-104).</summary>
[PacketHandler("Carbon.Pets")]
public sealed class PetHandlers
{
    /// <summary>The verbs about a pet share one budget (ADR-191 D8).</summary>
    private const string Budget = "entities:pets";

    private readonly IConnectionPort<IWorldPetService> _pets;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="PetHandlers"/> class.</summary>
    /// <param name="pets">Pet packets of the world a player stands in.</param>
    /// <param name="transports">Resolves the logical connection of a packet.</param>
    public PetHandlers(IConnectionPort<IWorldPetService> pets, ISessionTransportRegistry transports)
    {
        _pets = pets ?? throw new ArgumentNullException(nameof(pets));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x4102</c>. Makes a pet follow.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(EntityOpCode.SummonPet)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleSummonPetAsync(IPacketContext<SummonPet> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return PacketReplies.AnswerFailureAsync(
            context.Sender, _pets.Resolve(connectionId).SubmitPetCommandAsync(connectionId, PetAction.Summon, context.Packet.Slot, 0), EntityOpCode.SummonPet, context.CancellationToken);
    }

    /// <summary>Opcode <c>0x4104</c>. Puts the pet away.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(EntityOpCode.DismissPet)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleDismissPetAsync(IPacketContext<DismissPet> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return PacketReplies.AnswerFailureAsync(
            context.Sender, _pets.Resolve(connectionId).SubmitPetCommandAsync(connectionId, PetAction.Dismiss, 0, 0), EntityOpCode.DismissPet, context.CancellationToken);
    }

    /// <summary>Opcode <c>0x4106</c>. Feeds a pet.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(EntityOpCode.FeedPet)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleFeedPetAsync(IPacketContext<FeedPet> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return PacketReplies.AnswerFailureAsync(
            context.Sender, _pets.Resolve(connectionId).SubmitPetCommandAsync(connectionId, PetAction.Feed, context.Packet.Slot, context.Packet.BagSlot), EntityOpCode.FeedPet, context.CancellationToken);
    }

    /// <summary>Opcode <c>0x4108</c>. Releases a pet.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(EntityOpCode.ReleasePet)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleReleasePetAsync(IPacketContext<ReleasePet> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return PacketReplies.AnswerFailureAsync(
            context.Sender, _pets.Resolve(connectionId).SubmitPetCommandAsync(connectionId, PetAction.Release, context.Packet.Slot, 0), EntityOpCode.ReleasePet, context.CancellationToken);
    }
}
