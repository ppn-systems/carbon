// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Core.Spatial;

/// <summary>How far from the origin an operator command may send a player or a creature.</summary>
internal static class AdminTileLimits
{
    /// <summary>Farthest tile on each axis.</summary>
    public const int MaxTileFromOrigin = 1_000_000;

    /// <summary>Refuses a tile past the limit, naming it; <see langword="null"/> when both are within it.</summary>
    public static WorldAdminOutcome? Refuse(float tileX, float tileY)
    {
        float refused = Math.Abs(tileX) <= MaxTileFromOrigin ? tileY : tileX;
        return Math.Abs(refused) <= MaxTileFromOrigin
            ? null
            : WorldAdminOutcome.Failed(OpStatus.OutOfRange, refused.ToString(CultureInfo.InvariantCulture));
    }
}
