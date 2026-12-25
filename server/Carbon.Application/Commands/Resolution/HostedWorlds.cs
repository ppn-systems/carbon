// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.Commands.Resolution;

/// <summary>Resolves the word of a command that names a hosted world.</summary>
internal static class HostedWorlds
{
    public static bool Contains(IWorldAdminService world, string worldId)
    {
        IReadOnlyList<string> ids = world.WorldIds;
        for (int i = 0; i < ids.Count; i++)
        {
            if (string.Equals(ids[i], worldId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
