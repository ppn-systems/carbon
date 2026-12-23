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
    /// <summary>Opcode <c>0x120B</c>. Invites to, answers or forfeits a duel (ADR-084).</summary>
    [PacketOpcode(EntityOpCode.DuelCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleDuelCommandAsync(IPacketContext<DuelCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while suspended.
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        DuelAction action = context.Packet.Action;
        ulong target = context.Packet.TargetNetworkId;
        if (action is < DuelAction.Invite or > DuelAction.Forfeit)
        {
            await PacketReplies.SendMutationAsync(sender, OpStatus.Invalid, EntityOpCode.DuelCommand, ct).ConfigureAwait(false);
            return;
        }

        WorldMutationOutcome outcome = await _world.Duels.SubmitDuelCommandAsync(connectionId, action, target).ConfigureAwait(false);

        // A refusal of the duel rules already went out as a DuelStatus; only a queue failure would go unanswered.
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, EntityOpCode.DuelCommand, ct).ConfigureAwait(false);
        }
    }
}
