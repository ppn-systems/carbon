// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Bounties;

/// <summary>Tells the server's book which characters one world has, on that world's day.</summary>
internal sealed class BountyArrivals(BountyProgressBook? book, PlayerRegistry players, BountyToday today, ILogger logger) : IBountyArrivals
{
    public void Entered(Guid characterId) => book?.OnPlayerEntered(characterId, players, today.Day, logger);

    public void LeftLocked(Guid characterId) => book?.OnPlayerRemovedLocked(characterId, players);
}
