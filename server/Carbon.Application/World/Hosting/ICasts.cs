// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Ends a fishing cast that something broke. Call under the world lock.</summary>
internal interface ICasts
{
    void CancelCast(PlayerState state);
}
