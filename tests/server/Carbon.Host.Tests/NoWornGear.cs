// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;

namespace Carbon.Host.Tests;

/// <summary>Worn gear of a test that has none to recompute or show.</summary>
internal sealed class NoWornGear : IWornGear
{
    public void RecomputeDerivedStats(PlayerState state)
    {
    }

    public void RecomputeDerivedStats(PlayerState state, byte hotbarSlot)
    {
    }

    public void BroadcastEquipment(PlayerState state)
    {
    }
}
