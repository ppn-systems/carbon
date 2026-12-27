// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.World.Pairs;

/// <summary>A request that also lands in the invited player's chat as an Accept/Decline line (ADR-058 D9).</summary>
/// <param name="TargetConnectionId">The invited player's connection.</param>
/// <param name="RequesterNetworkId">The requesting player's network id.</param>
/// <param name="RequesterName">The requesting player's name (the line's argument).</param>
/// <param name="Kind">Which line.</param>
/// <param name="Seconds">How long it can be answered.</param>
/// <param name="Answer">Takes the invited connection, the requester's network id and whether they accepted.</param>
internal readonly record struct ChatInvitation(
    ulong TargetConnectionId,
    ulong RequesterNetworkId,
    string RequesterName,
    SystemNoticeKind Kind,
    int Seconds,
    Action<ulong, ulong, bool> Answer);
