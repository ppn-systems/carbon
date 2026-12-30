// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;

namespace Carbon.Host.Tests;

/// <summary>Worn gear of a test that has none to recompute or show.</summary>
internal sealed class NoWornGear : IWornGear
{
    public void RecomputeStats(PlayerState state)
    {
    }

    public void BroadcastEquipment(PlayerState state)
    {
    }
}
