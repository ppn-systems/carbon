// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Bosses;

namespace Carbon.Desktop.Networking.Session;

/// <summary>The scheduled world boss (ADR-102); the state lives in <see cref="Bosses.WorldBossSession"/>.</summary>
public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public WorldBossView WorldBoss => _worldBoss.View;

    // ADR-102 D7: the server refuses to build around the boss's spot without a word, so the reason is said here. A batch
    // that is only partly inside still goes out: the server places the rest.
    private bool IsRefusedByWorldBoss(ReadOnlySpan<(int X, int Y)> tiles)
    {
        WorldBossView boss = _worldBoss.View;
        if (!boss.IsOnMap || _world.ChunkWorld is not { } world)
        {
            return false;
        }

        int inside = 0;
        foreach ((int x, int y) in tiles)
        {
            inside += boss.ForbidsBuilding(x, y, world.TileSize) ? 1 : 0;
        }

        if (inside > 0)
        {
            lock (_world.Gate)
            {
                _hudNotifications.Add(HudNotice.Info(GameText.Get("world_boss.no_building")));
            }
        }

        return inside == tiles.Length;
    }
}
