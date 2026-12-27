// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Pets.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Pets;

/// <summary>Pet packets (ADR-104).</summary>
[PacketHandler("Carbon.Pets")]
public sealed class PetHandlers
{
    private readonly IConnectionPort<IWorldPetService> _pets;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="PetHandlers"/> class.</summary>
    public PetHandlers(IConnectionPort<IWorldPetService> pets, ISessionTransportRegistry transports)
    {
        _pets = pets ?? throw new ArgumentNullException(nameof(pets));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x4100</c>. Summons, dismisses, feeds or releases a pet (ADR-104).</summary>
    [PacketOpcode(EntityOpCode.PetCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandlePetCommandAsync(IPacketContext<PetCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while suspended.
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        PetAction action = context.Packet.Action;
        byte slot = context.Packet.Slot;
        byte bagSlot = context.Packet.BagSlot;
        if (action is < PetAction.Summon or > PetAction.Release)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, EntityOpCode.PetCommand, ct).ConfigureAwait(false);
            return;
        }

        WorldMutationOutcome outcome = await _pets.Resolve(connectionId).SubmitPetCommandAsync(connectionId, action, slot, bagSlot).ConfigureAwait(false);

        // A refusal of the pet rules already went out as a PetsChangedEvent; only a queue failure would go unanswered.
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, EntityOpCode.PetCommand, ct).ConfigureAwait(false);
        }
    }
}
