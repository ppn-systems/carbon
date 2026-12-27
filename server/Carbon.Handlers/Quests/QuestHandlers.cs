// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Quests;
using Carbon.Contracts.Adventures.Quests.C2S;
using Carbon.Contracts.Common;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Quests;

/// <summary>Quest packets (ADR-107).</summary>
[PacketHandler("Carbon.Quests")]
public sealed class QuestHandlers
{
    private readonly IConnectionPort<IWorldQuestService> _quests;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="QuestHandlers"/> class.</summary>
    public QuestHandlers(IConnectionPort<IWorldQuestService> quests, ISessionTransportRegistry transports)
    {
        _quests = quests ?? throw new ArgumentNullException(nameof(quests));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x408C</c>. Accepts, turns in, tracks or skips the current quest (ADR-107, ADR-121).</summary>
    [PacketOpcode(AdventureOpCode.QuestCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleQuestCommandAsync(IPacketContext<QuestCommand> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.QuestCommand, (connId, req) => req.Action switch
        {
            QuestAction.Accept => _quests.Resolve(connId).SubmitQuestAcceptAsync(connId),
            QuestAction.TurnIn => _quests.Resolve(connId).SubmitQuestTurnInAsync(connId, req.NpcNetworkId),
            QuestAction.Track => _quests.Resolve(connId).SubmitQuestTrackAsync(connId, req.Tracked),
            QuestAction.Skip => _quests.Resolve(connId).SubmitQuestSkipAsync(connId),
            _ => ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Invalid, 0)),
        });
}
