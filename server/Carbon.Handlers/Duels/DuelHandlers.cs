// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Duels.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Duels;

/// <summary>Duels (ADR-084).</summary>
[PacketHandler("Carbon.Duels")]
public sealed class DuelHandlers
{
    private readonly IConnectionPort<IWorldDuelService> _duels;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="DuelHandlers"/> class.</summary>
    public DuelHandlers(IConnectionPort<IWorldDuelService> duels, ISessionTransportRegistry transports)
    {
        _duels = duels ?? throw new ArgumentNullException(nameof(duels));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x40E0</c>. Invites to, answers or forfeits a duel (ADR-084).</summary>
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

        WorldMutationOutcome outcome = await _duels.Resolve(connectionId).SubmitDuelCommandAsync(connectionId, action, target).ConfigureAwait(false);

        // A refusal of the duel rules already went out as a DuelChangedEvent; only a queue failure would go unanswered.
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, EntityOpCode.DuelCommand, ct).ConfigureAwait(false);
        }
    }
}
