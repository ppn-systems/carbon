// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Gameplay.Input.WorldPresses;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A click with the ping key held points at the ground for the party and does nothing else (ADR-122).</summary>
internal sealed class PartyPingPress(IPartySession parties) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.Input.PingHeld)
        {
            return false;
        }

        _ = parties.TryPing(press.TileX, press.TileY, press.Input.PingKind);
        return true;
    }
}
