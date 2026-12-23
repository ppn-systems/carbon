// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Entities;

public sealed partial class EntityHandlers
{
    /// <summary>Opcode <c>0x120C</c>. Summons, dismisses, feeds or releases a pet (ADR-104).</summary>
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

        WorldMutationOutcome outcome = await _world.SubmitPetCommandAsync(connectionId, action, slot, bagSlot).ConfigureAwait(false);

        // A refusal of the pet rules already went out as a PetStatus; only a queue failure would go unanswered.
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, EntityOpCode.PetCommand, ct).ConfigureAwait(false);
        }
    }
}
