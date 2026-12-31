// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Networking.Core.Entities;

namespace Carbon.Desktop.Tests;

/// <summary>Brings a figure into the world and moves it the way the server does: by a spawn and by delta rows.</summary>
internal static class FigureMoves
{
    public static RemoteEntityState Figure(ulong networkId, EntityKind kind, Vector2 at)
    {
        using EntityEnteredViewEvent spawn = new() { NetworkId = networkId, Kind = kind, PositionX = at.X, PositionY = at.Y };
        return RemoteEntityState.FromSpawn(spawn, nameKey: null);
    }

    /// <summary>The server says the figure now moves at <paramref name="velocity"/>; a fast enough one turns it.</summary>
    public static void Walks(this RemoteEntityState figure, Vector2 velocity)
    {
        using EntityDeltaBatchEvent batch = new()
        {
            NetworkIds = new[] { figure.NetworkId },
            VelocitiesX = new[] { velocity.X },
            VelocitiesY = new[] { velocity.Y },
        };
        figure.ApplyDelta(batch, index: 0, snapshotTime: 1.0);
    }
}
