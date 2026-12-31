// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Gameplay.Input.WorldPresses;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A ping bound to a mouse button points at the tile under the cursor and needs no click.</summary>
internal sealed class BoundPingPress(IPartySession parties) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.Input.PingPressed)
        {
            return false;
        }

        _ = parties.TryPing(press.TileX, press.TileY, press.Input.PingKind);
        return true;
    }
}
