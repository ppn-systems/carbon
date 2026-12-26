// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Maps.Worlds;

namespace Carbon.Testing;

/// <summary>The operator's desk of a server that has one world, for the commands a test runs against it.</summary>
internal static class OneWorldDesk
{
    public static WorldOperatorDesk For(AuthoritativeWorld world)
    {
        Dictionary<string, AuthoritativeWorld> byId = new(StringComparer.OrdinalIgnoreCase) { [world.WorldId] = world };
        WorldSessions sessions = new([world], byId, world.WorldId, world.Shared, new ShutdownDoors(), []);
        WorldTransfers transfers = new(
            sessions, byId, new Dictionary<string, IReadOnlyList<WorldPortalLink>>(StringComparer.OrdinalIgnoreCase), world.Shared.CharacterWrites, null);
        return new WorldOperatorDesk([world], world, sessions, transfers);
    }
}
