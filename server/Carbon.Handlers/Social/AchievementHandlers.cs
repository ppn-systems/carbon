// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Session;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Adventures.Achievements.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Social;

/// <summary>Achievement and title requests (ADR-108).</summary>
[PacketHandler("Carbon.Social.Achievements")]
public sealed class AchievementHandlers
{
    private const int MaxTitleIdLength = 32;

    private readonly IAchievementService _achievements;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="AchievementHandlers"/> class.</summary>
    /// <param name="achievements">The achievement rules.</param>
    /// <param name="transports">Resolves the logical connection of a packet.</param>
    public AchievementHandlers(IAchievementService achievements, ISessionTransportRegistry transports)
    {
        _achievements = achievements ?? throw new ArgumentNullException(nameof(achievements));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x6060</c>. Sends progress or chooses the shown title.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(AdventureOpCode.AchievementCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public void HandleAchievementCommand(IPacketContext<AchievementCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        AchievementAction action = context.Packet.Action;
        string titleId = context.Packet.TitleId;
        if (action is > AchievementAction.SelectTitle || titleId is null || titleId.Length > MaxTitleIdLength)
        {
            return;
        }

        _achievements.Handle(_transports.ResolveLogicalConnectionId(context.Connection), action, titleId);
    }
}
