// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Session;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Achievements.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Social;

/// <summary>Achievement and title requests (ADR-108).</summary>
[PacketHandler("Carbon.Social.Achievements")]
public sealed class AchievementHandlers
{
    private const string Budget = "adventures:achievements";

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

    /// <summary>Sends the player its progress.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(AdventureOpCode.ListAchievements)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public void HandleListAchievements(IPacketContext<ListAchievements> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _achievements.Refresh(_transports.ResolveLogicalConnectionId(context.Connection));
    }

    /// <summary>Chooses the shown title.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(AdventureOpCode.SelectTitle)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public void HandleSelectTitle(IPacketContext<SelectTitle> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _achievements.SelectTitle(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TitleId);
    }
}
