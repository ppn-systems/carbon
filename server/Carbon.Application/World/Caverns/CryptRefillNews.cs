// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Social.Notices;
using Carbon.Maps.Data;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Caverns;

/// <summary>Who hears that crypt chests were filled again: every player near one of them, once. Call under the world lock.</summary>
internal sealed class CryptRefillNews(PlayerRegistry players, WorldSimulation simulation, WorldChatService notices, float tileSize)
{
    private const int NoticeRadiusTiles = 30;

    private readonly PlayerRegistry _players = players ?? throw new ArgumentNullException(nameof(players));
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly WorldChatService _notices = notices ?? throw new ArgumentNullException(nameof(notices));

    public void TellNearLocked(List<(int X, int Y)> chests)
    {
        float reach = NoticeRadiusTiles * tileSize;
        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            if (!_simulation.Entities.HasTransform(pair.Value.Entity))
            {
                continue;
            }

            Vector2 position = _simulation.Entities.GetTransform(pair.Value.Entity).Position;
            for (int i = 0; i < chests.Count; i++)
            {
                Vector2 chest = TileSpace.Middle(chests[i].X, chests[i].Y, tileSize);
                if (Vector2.DistanceSquared(position, chest) <= reach * reach)
                {
                    _notices.QueueSystemNoticeLocked(pair.Key, SystemNoticeKind.CryptChestRefilled, []);
                    break;
                }
            }
        }
    }
}
