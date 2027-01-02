// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Quests.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Adventures;

/// <summary>Quest packets (ADR-107).</summary>
[PacketHandler("Carbon.Quests")]
public sealed class QuestHandlers
{
    private const string Budget = "adventures:quests";

    private readonly IConnectionPort<IWorldQuestService> _quests;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="QuestHandlers"/> class.</summary>
    public QuestHandlers(IConnectionPort<IWorldQuestService> quests, ISessionTransportRegistry transports)
    {
        _quests = quests ?? throw new ArgumentNullException(nameof(quests));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Accepts the current quest (ADR-107).</summary>
    [PacketOpcode(AdventureOpCode.AcceptQuest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleAcceptQuestAsync(IPacketContext<AcceptQuest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.AcceptQuest, _quests, static (quests, connId, _) =>
            quests.Resolve(connId).SubmitQuestAcceptAsync(connId));

    /// <summary>Turns the finished quest in.</summary>
    [PacketOpcode(AdventureOpCode.TurnInQuest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleTurnInQuestAsync(IPacketContext<TurnInQuest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.TurnInQuest, _quests, static (quests, connId, req) =>
            quests.Resolve(connId).SubmitQuestTurnInAsync(connId, req.NpcNetworkId, req.Answer));

    /// <summary>Shows or hides the quest on the tracker.</summary>
    [PacketOpcode(AdventureOpCode.TrackQuest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleTrackQuestAsync(IPacketContext<TrackQuest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.TrackQuest, _quests, static (quests, connId, req) =>
            quests.Resolve(connId).SubmitQuestTrackAsync(connId, req.Tracked));

    /// <summary>Skips the current quest (ADR-121).</summary>
    [PacketOpcode(AdventureOpCode.SkipQuest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleSkipQuestAsync(IPacketContext<SkipQuest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.SkipQuest, _quests, static (quests, connId, _) =>
            quests.Resolve(connId).SubmitQuestSkipAsync(connId));
}
